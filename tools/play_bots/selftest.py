"""selftest.py <outdir of a run of "full" without findings>: breaks copies of the logs and expects check.py to notice each time"""
import json, os, shutil, subprocess, sys, tempfile
src = sys.argv[1]; H = os.path.dirname(os.path.abspath(__file__))
def run(d): return subprocess.run([sys.executable, "-I", f"{H}/check.py", d], capture_output=True, text=True).stdout
def case(name, file, change, expect):
    with tempfile.TemporaryDirectory() as d:
        for f in os.listdir(src):
            if f.endswith((".jsonl", ".txt")): shutil.copy(f"{src}/{f}", d)
        ev = [json.loads(l) for l in open(f"{d}/{file}.jsonl")]
        snaps = [e for e in ev if e["k"] == "snap"]; day = [e for e in snaps if e["state"] == "DayPhase"]; night = [e for e in snaps if e["state"] == "NightPhase"]
        change(ev, snaps, day, night)
        with open(f"{d}/{file}.jsonl", "w") as o:
            for e in ev: o.write(json.dumps(e) + "\n")
        out = run(d); ok = f"BUG? {expect}" in out and f"BUG? {expect}" not in base
        print("ok  " if ok else "MISS", name, "->", expect)
        return ok
base = run(src); r = []
def money(ev, s, d, n):
    for e in s[len(s)//2:]: e["money"][0] += 50
r.append(case("50 money from nowhere on the host", "p0", money, "money"))
r.append(case("client shows other money", "p1", money, "copies differ"))
def ghost(ev, s, d, n):
    for e in d[20:60]: e["teams"][0].append(e["teams"][0][0])
r.append(case("player twice in a team", "p1", ghost, "team list"))
def order(ev, s, d, n):
    for e in n[10:30]: e["rest"][0]["orders"] = [[99, 0]]; e["rest"][0]["left"] = [5]
r.append(case("order survives the day", "p0", order, "left over after the day"))
def seat(ev, s, d, n):
    for e in d[30:80]: e["seats"][0] = 9999
r.append(case("seat taken by nobody", "p0", seat, "stuck seat"))
def pos(ev, s, d, n):
    for e in d[20:80]:
        for c in e["cust"].values(): c[2] += 3
r.append(case("customers three metres off", "p1", pos, "copies differ"))
def hud(ev, s, d, n):
    for e in d[20:60]: e["hud"]["money"] = "$1"
r.append(case("wrong money on the screen", "p1", hud, "screen"))
r.append(case("exception", "p3", lambda ev, s, d, n: ev.insert(50, {"k": "log", "w": ev[50]["w"], "t": 0, "type": "Exception", "text": "NullReferenceException", "stack": "x"}), "error in log"))
def winner(ev, s, d, n):
    for e in ev:
        if e["k"] == "matchend": e["winner"] = 1 - e["winner"] if e["winner"] >= 0 else 0
if '"matchend"' in open(f"{src}/p1.jsonl").read(): r.append(case("client sees another winner", "p1", winner, "result"))
def rep(ev, s, d, n):
    for e in s[len(s)//2:]: e["opt"]["rep"] = [e["opt"]["rep"][0] + 1, e["opt"]["rep"][1] - 1]
if '"rep"' in open(f"{src}/p0.jsonl").read(): r.append(case("reputation without a reason", "p0", rep, "reputation"))
sys.exit(0 if all(r) else 1)
