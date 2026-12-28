"""check.py <outdir>: compares what the computers of one run saw and checks the rules. Lines with BUG need a look."""
import bisect, collections, glob, json, math, os, re, sys
D = sys.argv[1]; bugs = collections.OrderedDict(); notes = []
def bug(kind, text):
    bugs.setdefault(kind, []).append(text)
def note(t): notes.append(t)
cfg = dict(l.strip().split("=", 1) for l in open(f"{D}/config.txt").read().replace("LATE\n", "LATE=").splitlines() if "=" in l) if os.path.exists(f"{D}/config.txt") else {}
raw = open(f"{D}/config.txt").read().split("\n") if os.path.exists(f"{D}/config.txt") else []
for a, b in zip(raw[1::2], raw[2::2]): cfg[a] = b
LAT = (float(cfg.get("LATENCY", 0)) + float(cfg.get("JITTER", 0))) / 1000 + float(cfg.get("LOSS", 0)) * 0.05
P = {}
for f in sorted(glob.glob(f"{D}/p*.jsonl")):
    ev = []
    for l in open(f, errors="replace"):
        try: ev.append(json.loads(l))
        except ValueError: pass
    P[os.path.basename(f)[:-6]] = ev
if "p0" not in P: print("BUG no host log"); sys.exit(1)
def first(ev, k): return next((e for e in ev if e["k"] == k), None)
snaps, client, leave = {}, {}, {}
for p, ev in P.items():
    end = min([e["w"] for e in ev if e["k"] in ("leaving", "killed", "finished", "leaver", "menu")] or [9e18]); leave[p] = end
    s = [e for e in ev if e["k"] == "snap" and e["w"] < end]
    for e in s: # keyed by restaurant
        e["orders"] = [r and r["orders"] for r in e["rest"]]; e["counter"] = [r and r["counter"] for r in e["rest"]]; e["stations"] = [r and r["stations"] for r in e["rest"]]
        e["custstate"] = {i: c[0] for i, c in e["cust"].items()}; e["custseat"] = {i: c[1] for i, c in e["cust"].items()}
        e["item"] = {i: c[3:5] for i, c in e["players"].items()}; e["loot"] = {i: c[5] for i, c in e["players"].items()}; e["health"] = {i: c[6] for i, c in e["players"].items()}
    snaps[p] = s; c = first(ev, "playing"); client[p] = str(c["client"]) if c else None
H = snaps["p0"]; T0 = P["p0"][0]["w"]
def at(e): return f"{e['w']-T0:.1f}s r{e.get('round','?')} {e.get('state','')}"
def persist(p, name, test, limit, kind, sl=None):
    """test(snap) gives a text while something is wrong; report when it lasts longer than limit"""
    run = None; n = 0
    for e in (sl if sl is not None else snaps[p]) + [None]:
        t = test(e) if e else None
        if t:
            if run is None: run = [e, t, e]
            run[2] = e
        elif run:
            d = run[2]["w"] - run[0]["w"]
            if d >= limit: n += 1; bug(kind, f"{p} {name}: {run[1]} from {at(run[0])} for {d:.1f} s")
            run = None
    return n

# ---------- 1. errors and what the bots met
W = collections.Counter()
for p, ev in P.items():
    c = collections.OrderedDict()
    for e in ev:
        if e["k"] == "log" and e["type"] != "Log":
            key = (e["type"], re.sub(r"\d+", "N", e["text"])[:200])
            c.setdefault(key, []).append(e)
    for (ty, tx), l in c.items():
        late = l[0]["w"] >= leave[p]
        s = f"{p} {len(l)}x {l[0]['w']-T0:.1f}s{' (while leaving)' if late else ''}: {l[0]['text'][:260]} | {' < '.join(x for x in l[0].get('stack','').splitlines()[:7] if 'Debug' not in x)[:500]}"
        if ty == "Warning": W[f"{p}: {l[0]['text'][:160]}"] += len(l)
        else: bug("error in log", s)
    for e in ev:
        if e["k"] in ("problem", "boterror", "clickmiss", "nosetting", "nobutton"): (bug if e["k"] in ("problem", "clickmiss") else lambda k, t: note(f"{k}: {t}"))(e["k"], f"{p} {e['w']-T0:.1f}s " + str(e.get("what") or e.get("text") or e) + (f" ({e.get('detail')}, {e.get('state')})" if e.get("detail") else ""))
    for l in open(f"{D}/{p}.log", errors="replace") if os.path.exists(f"{D}/{p}.log") else []:
        if re.search(r"Crash!!!|SIGSEGV|Obtained \d+ stack frames|NullReferenceException", l): bug("player log", f"{p}: {l.strip()[:200]}"); break
    ref = [e for e in P[p] if e["k"] == "playing"]
    if not ref and any(e["k"] == "leaver" and str(e.get("how")).startswith("loading") for e in ev): continue
    if not ref: bug("did not play", p); continue
    if not first(ev, "leaver") and not first(ev, "finished") and p.startswith("p") and not any(e["k"] == "menu" and "did not start" in e.get("text", "") for e in ev) and not (cfg.get("HOSTLEAVE","none") != "none"): bug("did not reach the end", f"{p}: last {ev[-1]['k']} at {ev[-1]['w']-T0:.1f}s")
A = collections.defaultdict(lambda: [0, 0, []]); MS = collections.defaultdict(list)
for p, ev in P.items():
    for e in ev:
        if e["k"] != "act": continue
        if e["act"] == "start cooking" and e["ok"] and not e["want"]:
            e["ok"] = any(x["k"] == "log" and abs(x["w"] - e["w"]) < 1.5 and x["text"].startswith(f"[PlayerInteraction] Player {client[p]} started cooking") for x in P["p0"])
        if e["act"].startswith("steal,") and not e["want"] and " loot 0 " not in e["before"]: continue # a dropped bag was in hand before it began
        if e["act"] == "serve wrong dish" and e["ok"] and (m := re.search(r"Dish/(\d+) ", e["before"])) and any(x["k"] == "order" and x["what"] == "completed" and str(x["recipe"]) == m[1] and -0.5 < e["w"] - x["w"] < 0.5 and re.search(r"Player " + str(client[p]) + r" served customer " + str(x["customer"]) + "$", " ".join(y["text"] for y in P["p0"] if y["k"] == "log" and y["w"] >= x["w"] - 0.01 and y["w"] < x["w"] + 0.05 and "served customer" in y["text"])) for x in P["p0"]): continue # E meant another guest in reach, who ordered exactly this dish
        a = A[(e["act"], e["want"])]; a[0] += 1
        if e["ok"] and not e["act"].startswith("steal"): MS[p].append(e["ms"])
        if e["ok"] != e["want"]: a[1] += 1; a[2].append(f"{p} {e['w']-T0:.1f}s {e['about']} | {e['before']} -> {e['after']}")
for (act, want), (n, bad, ex) in sorted(A.items()):
    if bad and not want: bug("forbidden action worked", f"{act}: {bad} of {n}: {ex[0]}")
    note(f"action {act}{'' if want else ' (must fail)'}: {n}, unexpected {bad}" + "".join(f"\n      {x}" for x in ex[:4] if want))
for k in ("stuck", "giveup", "nospot"):
    l = [(p, e) for p, ev in P.items() for e in ev if e["k"] == k]
    if l:
        places = collections.Counter((e["why"], e.get("touch", "")) for _, e in l)
        note(f"{k}: {len(l)}; " + "; ".join(f"{w} touching [{t}] x{n}" for (w, t), n in places.most_common(6)) + f"; first {l[0][0]} {l[0][1]}")
        for p, e in l:
            if k == "stuck" and e["n"] >= 5: bug("player cannot get through (or bot fault)", f"{p} {e['w']-T0:.1f}s {e['why']} at {e['at']} to {e['to']} touching {e['touch']}")

# ---------- 2. host rules
S = {}
for e in P["p0"]:
    if e["k"] == "settings": S[e["asset"]] = e["v"]
day, night = S["DayPhaseSettings"], S["PhaseSettings"]
phases = [e for e in P["p0"] if e["k"] == "phase"]
note("phases: " + "  ".join(f"{e['w']-T0:.0f}s r{e['round']} {e['state']}" for e in phases))
size = S.get("LobbySettings", {}).get("maxPacketSize"); pk = {p: e for p, ev in P.items() for e in ev if e["k"] == "packets"}
if size and pk: # the size the game asks for, and what went over the wire
    wire = int((re.findall(r"biggest (\d+)", open(f"{D}/proxy.txt").read()) or [0])[-1]) if os.path.exists(f"{D}/proxy.txt") else 0
    if wire > size or any(e["driver"] == "default" or e["max"] > size or e["version"] != size for e in pk.values()): bug("packet size", f"the game asks for {size}, connections {[(p, e['driver'], e['max'], e['version']) for p, e in pk.items()]}, biggest packet {wire}")
    note(f"packets of at most {size} bytes asked for; {len(pk)} computers allow a message of {sorted(set(e['max'] for e in pk.values()))} in them; biggest packet seen {wire or 'not measured'}")
QUIET = ("Transition", "NightPhase", "GameOver")
want = {"DayPhase": night["dayPhaseDuration"], "NightPhase": night["nightPhaseDuration"], "Transition": night["transitionDuration"], "Starting": night["startCountdown"]}
for a, b in zip(phases, phases[1:]):
    if b["state"] == "GameOver" and (a["state"] != "NightPhase" or b["w"] - a["w"] < want["NightPhase"] - 0.7): note(f"match ended early, {b['w']-a['w']:.1f} s into {a['state']}"); continue
    if a["state"] == "Starting" and b["state"] == "WaitingForPlayers":
        h = next((h for h in H if h["w"] >= b["w"]), None); sizes = [len(t) for t in h["teams"]] if h else []
        old = next((h for h in reversed(H) if h["w"] < b["w"]), None); moved = [i for t in (0, 1) for i in h["teams"][t] if i in old["teams"][1 - t]] if h and old else []
        if moved and min(sizes) > 0: note(f"player {moved} was moved to the empty team, teams now {sizes}"); continue
        if not sizes or min(sizes) > 0 and sum(sizes) >= 2: bug("countdown", f"stopped after {b['w']-a['w']:.1f} s although the teams are {sizes}")
        elif any(x["state"] == "DayPhase" for x in phases): note(f"countdown stopped after {b['w']-a['w']:.1f} s with teams {sizes}, the match started later")
        elif sum(sizes) >= 2: bug("countdown", f"stopped after {b['w']-a['w']:.1f} s with {sum(sizes)} players left, all in one team {sizes}: nobody is moved to the empty team")
        else: note(f"countdown stopped after {b['w']-a['w']:.1f} s, players left {sizes}")
        continue
    if a["state"] in want and abs(b["w"] - a["w"] - want[a["state"]]) > 0.7: bug("phase length", f"r{a['round']} {a['state']} took {b['w']-a['w']:.1f} s, want {want[a['state']]}")
dayend = [e["w"] for e in phases if e["state"] == "Transition"]
nightend = [b["w"] for a, b in zip(phases, phases[1:]) if a["state"] == "NightPhase"]
def shortly(e, times, after): return any(after <= e["w"] - t for t in times[-1:] ) # helper for quiet phases
persist("p0", "orders at night", lambda e: e["state"] in QUIET and any(e["orders"]) and str(e["orders"]), 0.3, "left over after the day")
persist("p0", "stations at night", lambda e: e["state"] in QUIET and any(s[0] for r in e["stations"] for s in r) and str(e["stations"]), 0.3, "left over after the day")
persist("p0", "counter at night", lambda e: e["state"] in QUIET and any(e["counter"]) and str(e["counter"]), 0.3, "left over after the day")
if any(e["k"] == "hurtevent" for e in P["p0"]): # since then everybody is brought home at the end of the night
    for a, b in zip(H, H[1:]):
        if a["state"] == "NightPhase" and b["state"] == "DayPhase":
            for x in [x for x in H if b["w"] + 1 < x["w"] < b["w"] + 1.4][:1]:
                for t in (0, 1):
                    for c in x["teams"][t]:
                        if str(c) in x["players"] and x["players"][str(c)][0] * (1 if t else -1) < 5: bug("not at home", f"player {c} of team {t} is at {x['players'][str(c)][:3]} 1 s after the night")
def ref_time(p, w): # this computer played at that time
    return bool(snaps[p]) and snaps[p][0]["w"] + 1 < w < min(leave[p], snaps[p][-1]["w"]) - 1.5
def gone_at_once(b, aft, c, died): # put into the own vault just before the shot, or went home or into other hands in the same moment, because somebody stood there
    n = b["loot"][c]; t = next((t for t in (0, 1) if int(c) in b["teams"][t]), None); end = b["w"] + 0.8
    home = any(e["k"] == "log" and b["w"] <= e["w"] < end and (m := re.match(r"\[EconomyManager\] Team (\d) \+(\d+) ", e["text"])) and (int(m[1]) == 1 - t or int(m[1]) == t and e["w"] <= died) and int(m[2]) == n for e in P["p0"]) if t is not None else False
    return home or any(e["loot"].get(o, 0) == b["loot"].get(o, 0) + n for e in aft if e["w"] < end for o in e["loot"] if o != c)
persist("p0", "hands at night", lambda e: e["state"] in QUIET and any(i[0] for i in e["item"].values()) and str(e["item"]), 0.3, "left over after the day")
persist("p0", "seats at night", lambda e: e["state"] in QUIET and any(s != -1 for s in e["seats"]) and str(e["seats"]), 0.5, "left over after the day")
persist("p0", "loot by day", lambda e: e["state"] in ("DayPhase", "GameOver") and any(e["loot"].values()) and str(e["loot"]), 0.3, "left over after the night")
persist("p0", "customers at night", lambda e: e["state"] in QUIET and e["cust"] and f"{len(e['cust'])} customers", 22, "customer does not leave")
MOST = round(day["maxCustomers"] * (1 + day.get("moreCustomersPerExtraPlayer", 0) * max(0, max((len(e["players"]) for e in H), default=2) - 2))) # the largest number of players of the match
persist("p0", "too many customers", lambda e: len(e["cust"]) > MOST and len(e["cust"]), 0.3, "limit")
persist("p0", "counter too full", lambda e: any(len(c) > day["maxDishesOnCounter"] for c in e["counter"]) and str(e["counter"]), 0.1, "limit")
persist("p0", "seat of nobody", lambda e: [s for s in e["seats"] if s != -1 and str(s) not in e["cust"]] or None, 0.5, "stuck seat")
persist("p0", "negative money", lambda e: min(e["money"]) < 0 and str(e["money"]), 0, "money")
persist("p0", "order past its end", lambda e: any(x <= 0 for r in e["rest"] for x in r["left"]) and str(e["orders"]), 1.0, "stuck order")
persist("p0", "order of nobody", lambda e: [o for r in e["orders"] for o in r if str(o[0]) not in e["cust"]] or None, 0.4, "stuck order")
for i in {i for e in H for i in e["cust"]}:
    for st, lim in (("Walking", 62), ("Leaving", 23), ("Eating", day["eatingDuration"] + 1.5), ("Seated", day["customerPatience"] + 2)):
        persist("p0", f"customer {i}", lambda e: e["cust"].get(i, [""])[0] == st and st, lim, "stuck customer")
    persist("p0", f"customer {i}", lambda e: e["cust"].get(i, [""])[0] == "Seated" and not any(o[0] == int(i) for r in e["orders"] for o in r) and "seated without an order", 1.0, "stuck customer")
for r in range(2):
    for k in range(len(H[0]["stations"][r]) if H else 0):
        persist("p0", f"station {r}/{k}", lambda e: e["stations"][r][k][0] == 1 and "cooking", 16, "stuck station")
        persist("p0", f"station {r}/{k}", lambda e: e["stations"][r][k][0] == 2 and "done", day["burnTimeAfterDone"] + 1, "stuck station")
seat2 = lambda e: [s for s, n in collections.Counter(c[1] for c in e["cust"].values() if c[0] in ("Seated", "Eating") and c[1] >= 0).items() if n > 1] or None
persist("p0", "two on one seat", seat2, 0.2, "stuck seat")
for p in P:
    persist(p, "player off the floor", lambda e: [i for i, c in e["players"].items() if c[1] < -0.5 or c[1] > 6] or None, 0.3, "player position")
    persist(p, "same id twice", lambda e: any(len(set(l)) != len(l) for l in e["teams"]) and str(e["teams"]), 0.3, "team list")
    persist(p, "team list is not who plays", lambda e: sorted(map(str, sum(e["teams"], []))) != sorted(e["players"]) and f"teams {e['teams']} players {sorted(e['players'])}", 1.5 + LAT, "team list")
    persist(p, "reputation", lambda e: "rep" in e.get("opt", {}) and sum(e["opt"]["rep"]) != 100 and str(e["opt"]["rep"]), 0, "reputation")
    persist(p, "negative stock", lambda e: "stock" in e.get("opt", {}) and min(sum(e["opt"]["stock"], [])) < 0 and str(e["opt"]["stock"]), 0, "stock")

# ---------- 3. money: everything there is = start + pay
pays = [(e["w"], e["price"]) for e in P["p0"] if e["k"] == "order" and e["what"] == "completed"]
buys, spent = [], {} # what the server sold: its log says "Team t -price" just before "Team t bought x"
for e in P["p0"]:
    if e["k"] != "log": continue
    if m := re.match(r"\[EconomyManager\] Team (\d) -(\d+)", e["text"]): spent[int(m[1])] = int(m[2])
    if m := re.match(r"\[ShopManager\] Team (\d) bought (.+)", e["text"]): buys.append((e["w"], int(m[1]), m[2].strip(), spent[int(m[1])]))
base = last = None; moves = collections.Counter()
for a, b in zip(H, H[1:]):
    tot = lambda e: sum(e["money"]) + sum(e["loot"].values()) + sum(e.get("opt", {}).get("dropped", []))
    if base is None: base = tot(a)
    exp = lambda e: base + sum(x for w, x in pays if w <= e["w"]) - sum(b[3] for b in buys if b[0] <= e["w"])
    da, db = tot(a) - exp(a), tot(b) - exp(b)
    if da == db and last != da:
        if last is not None:
            bug("money", f"p0 {at(b)}: total changed by {da-last} without a paid order or purchase; money {b['money']} loot {b['loot']}")
        last = da
if H: note(f"money: start {base}, paid {sum(x for _, x in pays)} for {len(pays)} orders, spent {sum(b[3] for b in buys)} in the shop, end {H[-1]['money']} + loot {sum(H[-1]['loot'].values())}, unexplained {last}")

# ---------- 3b. stock: start + morning + shop - cooked
sdb = next((first(ev, "stockdb") for ev in P.values() if first(ev, "stockdb")), None)
if sdb and H and "stock" in H[0].get("opt", {}):
    names, n = sdb["ingredients"], len(sdb["ingredients"]); st = [[sdb["starting"]] * n for _ in (0, 1)]; hist = [(0, json.loads(json.dumps(st)))]
    carry = sdb.get("carry", False)
    cooked = 0; team_ = None
    for e in P["p0"]:
        if e["k"] == "cookstart": team_ = e["team"]; continue
        if e["k"] != "log": continue
        if "-> DayPhase" in e["text"]: st = [[max(x, sdb["morning"]) for x in t] for t in st]
        elif m := re.match(r"\[ShopManager\] Team (\d) bought (\d+) (\w+)$", e["text"].strip()):
            if m[3] in names: st[int(m[1])][names.index(m[3])] += int(m[2])
        elif m := re.match(r"\[CookingStation\] Station \d+ started cooking recipe (\d+)", e["text"]):
            if team_ is None: continue
            cooked += 1; st[team_] = [a - b for a, b in zip(st[team_], sdb["recipes"][int(m[1])][2])]
        else: continue
        hist.append((e["w"], json.loads(json.dumps(st))))
    hw = [h[0] for h in hist]
    def total(e): # with carrying: stock + hands + waiting stations, summed over the ingredients, because the order of a recipe's places is not logged
        s_ = [list(x) for x in e["opt"]["stock"]]
        if not carry: return s_
        t_ = [sum(x) for x in s_]
        for c, it in e["item"].items():
            t = next((t for t in (0, 1) if int(c) in e["teams"][t]), None)
            if it[0] == 1 and t is not None: t_[t] += 1
        for t, r in enumerate(e["stations"]): t_[t] += sum(bin(x[2]).count("1") for x in r if x[0] == 4)
        return t_
    want_ = lambda x: [sum(t) for t in x] if carry else x
    persist("p0", "stock", lambda e: "stock" in e["opt"] and total(e) != (x := want_(hist[bisect.bisect_right(hw, e["w"]) - 1][1])) and f"stock + hands + waiting stations {total(e)}, the events give {x}; stock {e['opt']['stock']} hands {e['item']} stations {e['stations']}", 0.4, "stock")
    note(f"ingredients are carried by hand: {carry}")
    note(f"stock at the end {H[-1]['opt']['stock']} of {names}; {cooked} dishes started, {len(buys)} purchases; ran out {sum(e['k'] == 'empty' for ev in P.values() for e in ev)}x, without the money to buy {sum(e['k'] == 'empty' and not e['canBuy'] for ev in P.values() for e in ev)}x, grey recipe met {sum(e['k'] == 'outofstock' for ev in P.values() for e in ev)}x")
    B = [(p, e) for p, ev in P.items() for e in ev if e["k"] == "buy"]
    ans = collections.Counter(re.sub(r" for .*| \d+ .*| tonight.*", "", e["answer"]) or "no answer" for _, e in B); note(f"shop answers: {dict(ans)}; answer after {sorted(e['ms'] for _, e in B if e['answered'])[len([1 for _, e in B if e['answered']]) // 2] if any(e['answered'] for _, e in B) else '-'} ms")
    for p, e in B:
        s = f"{p} {e['w']-T0:.1f}s {e['why']}: {e['name']} for {e['price']} with {e['money']}: {e['answer'] or 'no answer'}"
        if e["why"] == "duel": note("duel: " + s)
        if e["why"] == "far away" and e["answer"].startswith("Bought"): bug("shop", s)
        elif e["open"] and not e["had"] and not e["answered"] and e["why"] != "far away": bug("shop", s)
        elif e["answer"].startswith("Bought") and not any(abs(b[0] - e["w"]) < 2.5 and b[1] == e["team"] for b in buys): bug("shop", "server sold nothing: " + s)

# ---------- 4. every computer against the host at the same server time
ht = [e["t"] for e in H]
KEYS = ["state", "round", "money", "teams", "orders", "counter", "stations", "seats", "custstate", "custseat", "item", "loot", "health", "ammo", "opt"]
def window(t, a, b): return H[bisect.bisect_left(ht, t - a):bisect.bisect_right(ht, t + b)]
def near(pts, x, z):
    best = 9e9
    for (ax, az), (bx, bz) in zip(pts, pts[1:] or pts):
        dx, dz = bx - ax, bz - az; q = dx * dx + dz * dz
        u = 0 if q == 0 else max(0, min(1, ((x - ax) * dx + (z - az) * dz) / q))
        best = min(best, math.hypot(ax + u * dx - x, az + u * dz - z))
    return best
for p, s in snaps.items():
    if p == "p0" or not s: continue
    start = s[0]["w"]; end = min(H[-1]["w"], leave[p])
    s = [e for e in s if start + 1 < e["w"] < end]; n = 0
    for k in KEYS:
        n += persist(p, k, lambda e: (w := window(e["t"], 0.6 + LAT, 0.4 + LAT)) and all(h.get(k) != e.get(k) for h in w) and f"has {json.dumps(e.get(k))[:150]}, host {json.dumps(w[len(w)//2].get(k))[:150]}", 0.7 + LAT, "copies differ", s)
    lag = []
    def cust(e):
        w = window(e["t"], 0.9 + LAT, 0.3); far = []
        for i, c in e["cust"].items():
            pts = [(h["cust"][i][2], h["cust"][i][4]) for h in w if i in h["cust"]]
            if pts: d = near(pts, c[2], c[4]); lag.append(d); far += [f"customer {i} {d:.1f} m off"] if d > 0.6 else []
        return ", ".join(far)
    n += persist(p, "position", cust, 0.5, "copies differ", s)
    note(f"{p} (client {client[p]}): {len(s)} snapshots against the host, {n} lasting differences, customers at most {max(lag or [0]):.2f} m off")
tele = {}
for p, s in snaps.items():
    me = client[p]
    own = [(e["w"], e["players"][me][0], e["players"][me][2]) for e in s if me in e["players"]]; ow = [o[0] for o in own]
    for q, s2 in snaps.items():
        if q == p or not own: continue
        worst = [0]
        def far(e):
            if me not in e["players"] or not (own[0][0] + 1.5 < e["w"] < own[-1][0]) or e["w"] < s2[0]["w"] + 1.2: return None # who joins starts with old places and catches up
            l = own[max(0, bisect.bisect_left(ow, e["w"] - 0.9 - 2 * LAT) - 1):bisect.bisect_right(ow, e["w"]) + 1]
            d = near([(x, z) for _, x, z in l], e["players"][me][0], e["players"][me][2]); worst[0] = max(worst[0], d)
            return f"player {me} {d:.1f} m away from where its owner is" if d > 0.6 else None
        persist(q, "position", far, 0.4, "copies differ", s2); tele[(p, q)] = worst[0]
if tele: note("players: a copy is at most " + ", ".join(f"{d:.2f} m ({q} sees {p})" for (p, q), d in sorted(tele.items(), key=lambda x: -x[1])[:3]) + " beside the owner's path")

# ---------- 4b. reputation and the end of the match
MS_ = S.get("MatchSettings")
if MS_ and any("rep" in e["opt"] for e in H):
    ch = []
    for e in P["p0"]:
        if e["k"] == "order" and e["what"] == "completed": ch.append((e["w"], e["team"], round(e["gain"] * 100)))
        if e["k"] == "order" and e["what"] == "cancelled" and e["left"] <= 0: ch.append((e["w"], e["team"], -MS_["lostCustomerPenalty"]))
        if e["k"] == "death":
            t = lambda c: next((i for s in H if s["w"] <= e["w"] for i in (0, 1) if c in s["teams"][i]), None)
            v, k = t(e["victim"]), t(e["killer"])
            if v is not None: ch.append((e["w"], v, -MS_["deathPenalty"] - (MS_["killGain"] if k is not None and k != v else 0)))
    over = next((x["w"] for x in phases if x["state"] == "GameOver"), 9e18)
    def rep(e):
        a = 50
        for w, t, n in ch:
            if w <= e["w"] and w <= over: a = max(0, min(100, a + (n if t == 0 else -n)))
        return "rep" in e["opt"] and a != e["opt"]["rep"][0] and f"team A has {e['opt']['rep'][0]}, the events give {a}"
    persist("p0", "reputation", rep, 0.3, "reputation")
    note(f"reputation at the end {H[-1]['opt'].get('rep')}, last chance {H[-1]['opt'].get('last')}, winner {H[-1]['opt'].get('winner')}")
    for a, b in zip(H, H[1:]):
        if a["opt"].get("last") != b["opt"].get("last"): note(f"last chance {a['opt'].get('last')} -> {b['opt'].get('last')} at {at(b)}, reputation {b['opt']['rep']}")
TXT = {0: "red team won", 1: "blue team won", -1: "draw"}
hostend = first(P["p0"], "matchend")
if hostend:
    w = hostend["winner"]; note(f"match ended {hostend['w']-T0:.1f}s, winner {w}")
    empty = any(not t for t in H[-1]["teams"]); L = next((e for e in P["p0"] if e["k"] == "snap" and e["state"] == "GameOver"), H[-1]) # carried money is back in the vaults
    lead = L["opt"]["rep"][0] - 50 or L["money"][0] - L["money"][1]
    if not empty and w != (0 if lead > 0 else 1 if lead < 0 else -1): bug("wrong winner", f"{w} with {L['opt']['rep']} {L['money']}")
for p, ev in P.items():
    m = [e for e in ev if e["k"] == "menu"]; me = first(ev, "matchend"); k = first(ev, "killed")
    for e in m:
        note(f"{p} back in the menu at {e['w']-T0:.1f}s, reads \"{e['text']}\"")
        if e["network"]: bug("menu", f"{p} network still runs")
        if e.get("track") not in (None, "", "Menu") or e.get("loops", 0) > 0: bug("sound", f"{p} in the menu: music {e['track']}, kitchen loops {e['loops']}")
        if e.get("controls") is False: bug("menu", f"{p} controls are still switched off")
        if e["cursor"] != "None" or e["managers"] != 1: bug("menu", f"{p} {e}")
        if me and TXT[me["winner"]] not in e["text"]: bug("menu", f"{p} saw the end but reads \"{e['text']}\"")
    if hostend and not k and not first(ev, "leaver") and not me and snaps[p]: bug("result", f"{p} never got the result; menu {[e['text'] for e in m]}")
    if me and hostend and me["winner"] != hostend["winner"]: bug("result", f"{p} thinks {me['winner']} won, host says {hostend['winner']}")
    if me and not m and not k: bug("menu", f"{p} did not come back to the menu")
if not hostend: note(f"no end of the match; last state on the host {phases[-1]['state'] if phases else '?'} round {phases[-1]['round'] if phases else '?'}, reached at {phases[-1]['w']-T0:.0f}s, watched until {P['p0'][-1]['w']-T0:.0f}s")

# ---------- 4c. the fight
hostshots = [e for e in P["p0"] if e["k"] == "shot"]; cs = [e for e in P["p0"] if e["k"] == "cs"]; cw = [e["w"] for e in cs]
if hostshots:
    COMB = S.get("CombatSettings") or {}; why = collections.Counter(); own = pred = ok_pred = extra = 0; examples = []; total_ref = 0; drift = []
    hostday = [(e["w"], e["state"]) for e in P["p0"] if e["k"] == "snap"]; hdw = [x[0] for x in hostday]
    for p, ev in P.items():
        if p == "p0" or p not in client or not client[p]: continue
        me = client[p]; mine = [e for e in ev if e["k"] == "shot" and e["own"] and e["w"] < leave[p]]; theirs = [e for e in hostshots if str(e["by"]) == me]; used = set()
        def match(c, exact):
            for j, h in enumerate(theirs):
                if j in used or not (-0.05 < h["w"] - c["w"] < 1.5): continue
                if not exact or math.dist(h["from"], c["from"]) < 0.02: used.add(j); return h
        got = [match(c, True) for c in mine]; got = [g or match(c, False) if c["w"] < leave[p] - 1.5 else g for g, c in zip(got, mine)]
        for c, g in zip(mine, got):
            if c["w"] > leave[p] - 1: continue
            own += 1; pred += c["hit"]
            if g:
                ok_pred += c["hit"] and g["hit"]; extra += g["hit"] and not c["hit"]
                continue
            total_ref += 1; i = bisect.bisect_left(cw, c["w"] + LAT); near_ = [x["p"][me] for x in cs[max(0, i - 4):i + 5] if me in x["p"] and abs(x["w"] - c["w"] - LAT) < 0.15]
            last = max([h["w"] for h in theirs if h["w"] <= c["w"] + LAT + 0.05] or [0]); state = hostday[min(bisect.bisect_left(hdw, c["w"] + LAT), len(hostday) - 1)][1]
            r = "phase was over" if state != "NightPhase" or not near_ else "dead on the server" if any(x[1] <= 0 for x in near_) else "reloading on the server" if any(x[3] for x in near_) else "magazine empty on the server" if any(x[2] <= 0 for x in near_) else "place more than 3 m off" if min(math.dist([x[0][0], x[0][1]+1.1, x[0][2]], c["from"]) for x in near_) > 3 else f"too fast after the last shot" if c["w"] + LAT - last < 0.25 else "unknown"
            why[r + (", looked like a hit" if c["hit"] else "")] += 1
            if r in ("unknown", "too fast after the last shot") and len(examples) < 4: examples.append(f"{p} {c['w']-T0:.2f}s ammo {c['ammo']} last accepted {c['w'] - last:.2f} s before, server {near_[len(near_)//2] if near_ else None}")
        conf = sum(e["k"] == "confirmed" and e["w"] < leave[p] for e in ev); hh = sum(h["hit"] and h["w"] < leave[p] - 0.6 for h in theirs)
        if conf > sum(h["hit"] for h in theirs) + 1 or conf < hh - 1: bug("fight", f"{p} heard {conf} confirmed hits, the server gave {hh}")
    note(f"fight: remote clients fired {own} shots, server refused {total_ref} {dict(why)}")
    note(f"fight: {pred} looked like a hit on the shooter's screen, {ok_pred} of them hit on the server ({100*ok_pred/max(1,pred):.0f}%); {extra} hit only on the server; host's own shots {sum(e['own'] for e in hostshots)}")
    for x in examples: note("refused: " + x)
    hp0 = [e for e in P["p0"] if e["k"] == "hp"]; hits = [e for e in hp0 if e["now"] < e["was"] and e["state"] == "NightPhase"]
    false = [(p, e) for p, ev in P.items() for e in ev if e["k"] == "hp" and 0 < e["now"] < e["was"] and e["state"] == "NightPhase" and not any(h["of"] == e["of"] and h["was"] == e["was"] and h["now"] == e["now"] and abs(h["w"] - e["w"]) < 1.5 + LAT for h in hits)]
    if any(e["k"] == "hurtevent" for e in P["p0"]): # sound and flinch come with an own message now
        false = []; real = [h for h in P["p0"] if h["k"] == "hp" and 0 < h["now"] < h["was"] and h["state"] == "NightPhase" and not any(x["k"] == "phase" and 0 <= x["w"] - h["w"] < 0.1 for x in P["p0"])] # the end of a boost comes with the end of the night
        for p, ev in P.items():
            for e in ev:
                if e["k"] == "hurt" and not any(h["k"] == "hp" and h["now"] < h["was"] and h["state"] == "NightPhase" and h["of"] == e["of"] and -0.1 < e["w"] - h["w"] < 1 + 2 * LAT for h in P["p0"]): bug("false hit", f"{p} {e['w']-T0:.1f}s flinch of player {e['of']} without a hit on the server")
            late = [h for h in real if (joined := first(ev, "playing")) and max(ev[0]["w"] + 12, joined["w"] + 2) < h["w"] < ev[-1]["w"] - 3 and not any(e["k"] == "hurt" and e["of"] == h["of"] and -0.1 < e["w"] - h["w"] < 1 + 2 * LAT for e in ev)]
            if late and any(e["k"] == "hurt" for e in ev): bug("missed hit", f"{p} heard nothing of {len(late)} hits, first at {late[0]['w']-T0:.1f}s")
    for p, e in false: bug("false hit", f"{p} {e['w']-T0:.1f}s: health of player {e['of']} {e['was']} -> {e['now']} while this computer still has night: sound and flinch without a shot")
    note(f"health boosts that ended at dawn: {sum(e['was'] > 100 and e['now'] == 100 and e['state'] != 'NightPhase' for e in hp0)}; hits {len(hits)}, deaths {sum(e['now'] <= 0 for e in hits)}")
    dead_with = 0
    for d in [e for e in hits if e["now"] <= 0]:
        c = str(d["of"]); before = [e for e in H if d["w"] - 0.35 < e["w"] < d["w"]]; aft = [e for e in H if d["w"] + 0.05 < e["w"] < d["w"] + 0.6]
        if before and before[-1]["loot"].get(c, 0) > 0 and aft:
            dead_with += 1
            if any(e["loot"].get(c, 0) > 0 for e in aft[2:]) or not any(e["opt"].get("dropped") for e in aft) and not gone_at_once(before[-1], aft, c, d["w"]): bug("fight", f"player {c} died with {before[-1]['loot'][c]} at {at(before[-1])}: afterwards loot {aft[-1]['loot'].get(c)} dropped {aft[-1]['opt'].get('dropped')}")
        back = next((e for e in hp0 if e["of"] == d["of"] and e["w"] > d["w"] and e["now"] > 0), None)
        if back and back["w"] - d["w"] > 6.3: bug("fight", f"player {c} was dead for {back['w']-d['w']:.1f} s")
        d["for"] = back["w"] - d["w"] if back else None
    took = [(e["w"], m[1]) for e in P["p0"] if e["k"] == "log" and (m := re.match(r"\[PlayerHeist\] Player (\d+) took", e["text"]))]
    for t, c in took:
        x = [h for h in hits if str(h["of"]) == c and t - 1.85 < h["w"] < t - 0.03]
        if x: bug("fight", f"player {c} stole at {t-T0:.1f}s although hit {t-x[-1]['w']:.2f} s before")
    cancelled = sum(1 for p, ev in P.items() for e in ev if e["k"] == "act" and e["act"].startswith("steal") and not e["ok"] and any(str(h["of"]) == client[p] and e["w"] - e["ms"]/1000 - 0.2 < h["w"] < e["w"] for h in hits))
    note(f"fight: {dead_with} died carrying money, {cancelled} thefts broken off by a hit, dead for {', '.join(sorted({f'{d['for']:.1f}' for d in hits if d.get('for')}))} s")
    for p, ev in P.items():
        for e in ev:
            if e["k"] == "respawn" and not any(x["k"] == "phase" and x["state"] in ("DayPhase", "GameOver") and abs(x["w"] - e["w"]) < 0.7 for x in ev) and (e["fromSpawn"] > 1.6 or math.dist(e["at"], e["soon"]) > 1.5): bug("respawn", f"{p} {e['w']-T0:.1f}s stands up {e['fromSpawn']:.1f} m from a spawn point, 0.1 s later moved {math.dist(e['at'], e['soon']):.1f} m")
            if e["k"] == "deadtry" and (e["moved"] > 0.3 or e["shots"] or e["loot"]): bug("dead acts", f"{p} {e['w']-T0:.1f}s {e}")
    rs = [e for ev in P.values() for e in ev if e["k"] == "respawn"]; dt = [e for ev in P.values() for e in ev if e["k"] == "deadtry"]
    note(f"respawns on the owner's computer {len(rs)}, at most {max([e['fromSpawn'] for e in rs] or [0]):.1f} m from a spawn point; the dead tried to act {len(dt)}x")

# ---------- 5. what the screen says
for p, s in snaps.items():
    def team(e): return next((t for t in (0, 1) if client[p] and int(client[p]) in e["teams"][t]), None)
    s = [e for e in s if "hud" in e and e["w"] > (s[0]["w"] + 1.5 if s else 0)]
    persist(p, "HUD shown", lambda e: e["hud"]["on"] != (e["state"] == "DayPhase") and f"on={e['hud']['on']}", 0.6, "screen", s)
    persist(p, "HUD money", lambda e: e["hud"]["on"] and team(e) is not None and e["hud"]["money"].replace(",", "") != f"${e['money'][team(e)]}" and f"{e['hud']['money']} but the team has {e['money'][team(e)]}", 0.6, "screen", s)
    persist(p, "HUD orders", lambda e: e["hud"]["on"] and team(e) is not None and e["hud"]["orders"] != len(e["orders"][team(e)]) and f"{e['hud']['orders']} lines, {len(e['orders'][team(e)])} orders", 0.8, "screen", s)
    persist(p, "carried item panel", lambda e: e["hud"]["on"] and client[p] in e["item"] and e["hud"]["carry"] != (e["item"][client[p]][0] != 0) and f"{e['hud']['carry']} item {e['item'][client[p]]}", 0.6, "screen", s)
    persist(p, "HUD timer", lambda e: e["hud"]["on"] and (m := re.match(r"(\d+):(\d+)", e["hud"]["timer"])) and abs(int(m[1]) * 60 + int(m[2]) - e["timer"]) > 1.7 and f"{e['hud']['timer']} but {e['timer']:.0f} s", 0.6, "screen", s)
    persist(p, "recipe panel at night", lambda e: e["hud"]["recipes"] and e["state"] != "DayPhase" and "open", 0.5, "screen", s)
    persist(p, "order bubbles", lambda e: e["bubbles"] != sum(len(o) for o in e["orders"] if o) and f"{e['bubbles']} bubbles, orders {e['orders']}", 0.8, "screen", s)
    for who in sorted({i for e in s for i in e["players"]}): # each player alone: putting down takes 0.3 s, and one after another must not add up
        persist(p, "plates in hands", lambda e, who=who: who in e["players"] and (c := e["players"][who])[7] != (c[3] != 0) and f"player {who} holds {c[7]} item {c[3:5]}", 1.2, "screen", s)

MUSIC = {"DayPhase": "Day", "Transition": "Night", "NightPhase": "Night"}
for p, s in snaps.items():
    persist(p, "music", lambda e: "track" in e and e["track"] != MUSIC.get(e["state"], "Menu") and f"{e['track']} music", 0.5, "sound", s[8:])
    persist(p, "kitchen loops", lambda e: e.get("loops", -1) >= 0 and e["loops"] > sum(x[0] == 1 for r in e["stations"] for x in r) and f"{e['loops']} loops, stations {e['stations']}", 0.5, "sound", s[8:])
    persist(p, "kitchen silent", lambda e: e.get("loops", -1) == 0 and any(x[0] == 1 for r in e["stations"] for x in r) and f"stations {e['stations']}", 0.8, "sound", s[8:])
c = [e["what"] for ev in P.values() for e in ev if e["k"] == "checked"]
if c: note(f"pause menu checks that passed: {len(c)}: " + ", ".join(sorted({x[12:] for x in c})))

# ---------- 6. people who come and go
for p, ev in P.items():
    l = first(ev, "leaver")
    if l:
        c = str(l["client"]); gone = next((e for e in P["p0"] if e["k"] == "snap" and e["w"] > l["w"] and c not in e["players"]), None)
        note(f"{p} left ({l['how']}) at {l['w']-T0:.1f}s with loot {l['loot']} item {l['item']}; host noticed after {gone['w']-l['w']:.1f} s" if gone else f"{p} left" + (" (the host)" if p == "p0" else ", host never noticed"))
        if not gone and p != "p0": bug("leaver stays", f"{p} client {c}")
    j = first(ev, "playing"); st = first(ev, "start")
    if j and j["state"] not in ("WaitingForPlayers", "Starting"): note(f"{p} joined during {j['state']} at {j['w']-T0:.1f}s, {j['w']-st['w']:.1f} s after starting to connect, team {next((t for t in (0,1) if snaps[p] and int(client[p]) in snaps[p][-1]['teams'][t]), None)}")

# ---------- 7. numbers
for e in H: e.setdefault("opt", {})
for r in sorted({e["round"] for e in H}):
    ws = [e["w"] for e in H if e["round"] == r]; o = collections.Counter((e["what"], e["team"]) for e in P["p0"] if e["k"] == "order" and ws[0] <= e["w"] <= ws[-1])
    note(f"round {r}: " + ", ".join(f"team {t}: " + " ".join(f"{w} {o[(w, t)]}" for w in ("created", "completed", "cancelled")) for t in (0, 1)) + f"; most customers {max(len(e['cust']) for e in H if e['round'] == r)}")
st = [e["ms"] for ev in P.values() for e in ev if e["k"] == "act" and e["act"] == "steal" and e["ok"]]
if st: note(f"a theft took {min(st)} to {max(st)} ms")
for p, ev in P.items(): # how many robberies fit into a night
    for a, b in zip(phases, phases[1:]):
        if a["state"] != "NightPhase": continue
        done = [e["w"] - a["w"] for e in ev if e["k"] == "act" and e["ok"] and e["act"] == "bring home" and a["w"] < e["w"] < b["w"]]
        if done and p in client: note(f"{p} robberies in night {a['round']} ({b['w']-a['w']:.0f} s): {len(done)}, home at {', '.join(f'{x:.1f}' for x in done)} s")
# the table for balancing, also as economy.json
rows = []; stolen = [(e["w"], int(m[2]), int(m[1])) for e in P["p0"] if e["k"] == "log" and (m := re.match(r"\[PlayerHeist\] Player \d+ took (\d+) from team (\d)", e["text"]))]
allsnaps = [e for e in P["p0"] if e["k"] == "snap"]
for r in sorted({e["round"] for e in H}):
    R_ = [e for e in allsnaps if e["round"] == r]; day = [e for e in R_ if e["state"] == "DayPhase"]; ngt = [e for e in R_ if e["state"] == "NightPhase"]; after = next((e for e in allsnaps if ngt and e["w"] > ngt[-1]["w"]), R_[-1])
    if not day: continue
    a, z = day[0]["w"] - 0.3, after["w"]
    for t in (0, 1):
        o = [e for e in P["p0"] if e["k"] == "order" and e["team"] == t and a <= e["w"] <= z]; d = [e for e in o if e["what"] == "completed"]; b = [x for x in buys if x[1] == t and a <= x[0] <= z]
        rows.append(dict(round=r, team=t, players=len(day[-1]["teams"][t]), orders=sum(e["what"] == "created" for e in o), served=len(d), lost=sum(e["what"] == "cancelled" for e in o), income=sum(e["price"] for e in d),
            recipes={sdb["recipes"][i][0] if sdb else str(i): c for i, c in sorted(collections.Counter(e["recipe"] for e in d).items())}, ordered={sdb["recipes"][i][0] if sdb else str(i): c for i, c in sorted(collections.Counter(e["recipe"] for e in o if e["what"] == "created").items())},
            ingredients=sum(x[3] for x in b if re.match(r"\d+ ", x[2])), boosts=sum(x[3] for x in b if not re.match(r"\d+ ", x[2])), evening=day[-1]["money"][t], taken=sum(x[2] for x in stolen if x[1] == t and a <= x[0] <= z),
            morning=after["money"][t], rep_day=day[-1].get("opt", {}).get("rep", [None] * 2)[t], rep_end=after.get("opt", {}).get("rep", [None] * 2)[t]))
json.dump(rows, open(f"{D}/economy.json", "w"), indent=0)

# money notices: every member of the right team reads them, the other team does not. A later line replaces an earlier one, so a miss right before another line is only counted.
if any(e["k"] == "notice" and e["text"].startswith("$") for ev in P.values() for e in ev):
    KIND = {"was stolen": "stolen", "is back in the vault": "in", "brought home": "in"}
    facts = [("stolen", w, t, n) for w, t, n in stolen]
    for e in P["p0"]:
        if e["k"] == "log" and (m := re.match(r"\[EconomyManager\] Team (\d) \+(\d+) ", e["text"])):
            st = next((h["state"] for h in reversed(H) if h["w"] <= e["w"]), "")
            if st == "NightPhase": facts.append(("in", e["w"], int(m[1]), int(m[2])))
    def total(kind, w, t, n): # one line may stand for several amounts
        l = [f[3] for f in facts if f[0] == kind and f[2] == t and -6 - 2 * LAT < f[1] - w < 0.3]; sums = {0}
        for x in l: sums |= {y + x for y in sums}
        return n in sums
    seen = collections.Counter(); replaced = 0
    for p, ev in P.items():
        N = [e for e in ev if e["k"] == "notice"]
        for e in N:
            m = re.match(r"\$(\d+) (.+)", e["text"]); kind = m and next((v for k, v in KIND.items() if k in m[2]), None)
            if not kind: continue
            seen[(p, e["team"], next(k for k in KIND if k in m[2]))] += 1
            if not total(kind, e["w"], e["team"], int(m[1])): bug("money notice", f"{p} of team {e['team']} reads \"{e['text']}\" at {e['w']-T0:.1f}s, the server moved no such amount for that team")
        for kind, w, t, n in facts:
            if client[p] is None: continue # left before the match
            team = next((k for h in reversed(H) if h["w"] <= w for k in (0, 1) if int(client[p]) in h["teams"][k]), -1)
            if team != t or not ref_time(p, w): continue
            near_ = [e for e in N if -0.3 < e["w"] - w < 5 + 2 * LAT and any(k in e["text"] for k, v in KIND.items() if v == kind)]
            if near_: continue
            if any(-0.3 < e["w"] - w < 1.5 + 2 * LAT for e in N): replaced += 1; continue
            bug("money notice", f"{p} of team {t} was not told about {n} ({kind}) at {w-T0:.1f}s")
    for p in P: # what a player read in all, a line that grew counted once, against what the server moved for the team
        if not snaps[p] or client[p] is None: continue
        team = next((k for k in (0, 1) for h in reversed(H) if int(client[p]) in h["teams"][k]), -1); read = collections.Counter(); prev = None
        for e in [e for e in P[p] if e["k"] == "notice"]:
            if not (m := re.match(r"\$(\d+) (.+)", e["text"])) or not any(k in m[2] for k in KIND): prev = None; continue
            n = int(m[1])
            if prev and prev[0] == m[2] and n > prev[1] and e["w"] - prev[2] < 1.1: read[m[2]] += n - prev[1]
            else: read[m[2]] += n
            prev = (m[2], n, e["w"])
        moved = {k: sum(f[3] for f in facts if f[0] == k and f[2] == team and ref_time(p, f[1])) for k in ("stolen", "in")}
        note(f"{p} read in all: {dict(read)}; the server moved for the team: {moved}")
    lines = [(a, b) for ev in P.values() for l in [[e for e in ev if e["k"] == "notice"]] for a, b in zip(l, l[1:])]
    note(f"notices replaced by a different line after less than 1 s: {sum(b['w'] - a['w'] < 1 and re.sub(chr(92) + 'd+', '', a['text']) != re.sub(chr(92) + 'd+', '', b['text']) for a, b in lines)} of {len(lines)}")
    note("money notices: " + ", ".join(f"{p} team {t} \"{k}\" {n}x" for (p, t, k), n in sorted(seen.items())) + f"; {replaced} replaced by another line at once; {len([f for f in facts if f[0]=='stolen'])} thefts, {len([f for f in facts if f[0]=='in'])} payments at night on the server")
note("economy: round team players | orders served lost | income | spent ingredients boosts | money evening | stolen from it, money next morning | reputation after day, after night | dishes")
for x in rows: note(f"   {x['round']} {'red ' if x['team'] == 0 else 'blue'} {x['players']} | {x['orders']:3} {x['served']:3} {x['lost']:3} | {x['income']:5} | {x['ingredients']:4} {x['boosts']:4} | {x['evening']:5} | {x['taken']:4} {x['morning']:5} | {x['rep_day']} {x['rep_end']} | {x['recipes']} of {x['ordered']}")
deaths = [e for e in P["p0"] if e["k"] == "death"]; note(f"thefts {sum(1 for ev in P.values() for e in ev if e['k']=='act' and e['act']=='steal' and e['ok'])}, brought home {sum(1 for ev in P.values() for e in ev if e['k']=='act' and e['act']=='bring home' and e['ok'])}, deaths {len(deaths)}")
for p, m in sorted(MS.items()): m.sort(); note(f"{p}: E to effect median {m[len(m)//2]} ms, slowest {m[-1]} ms ({len(m)} actions)")
for p, ev in P.items():
    f = collections.defaultdict(list)
    for e in ev:
        if e["k"] == "fps" and snaps[p] and snaps[p][0]["w"] + 3 < e["w"] < leave[p]: f[e["state"]].append(e)
    gfx = first(ev, "boot")["gfx"]
    note(f"{p}{' WITH PICTURE' if gfx else ''} frames: " + ", ".join(f"{s} avg {sum(x['avg']*x['n'] for x in l)/sum(x['n'] for x in l):.1f} p95 {sorted(x['p95'] for x in l)[len(l)//2]:.1f} worst {max(x['max'] for x in l):.0f} ms" for s, l in f.items()))
if os.path.exists(f"{D}/load.txt"):
    l = [x.split() for x in open(f"{D}/load.txt")]; note(f"computer meanwhile: load {min(float(x[2]) for x in l):.0f} to {max(float(x[2]) for x in l):.0f} on {os.cpu_count()} cores, Unity editors running up to {max(x[-1] for x in l)}")
for w, n in W.most_common(12): note(f"warning {n}x {w}")
if os.path.exists(f"{D}/timeout.txt"): bug("timeout", open(f"{D}/timeout.txt").read().strip())

print(f"=== {D}: {sum(map(len, bugs.values()))} findings")
for k, l in bugs.items():
    print(f"BUG? {k}: {len(l)}")
    for x in l[:6]: print("   ", x)
    if len(l) > 6: print(f"    ... {len(l)-6} more")
print("--- notes"); [print("  ", x) for x in notes]
sys.exit(1 if bugs else 0)
