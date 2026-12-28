"""UDP proxy: <listen> <target> <delay ms> <jitter ms> <loss %> <seed>. One socket to the host per client."""
import heapq, random, select, socket, sys, time
listen, target = int(sys.argv[1]), int(sys.argv[2])
delay, jitter, loss = float(sys.argv[3]) / 1000, float(sys.argv[4]) / 1000, float(sys.argv[5]) / 100
rng = random.Random(int(sys.argv[6]))
front = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); front.bind(("127.0.0.1", listen))
backs, owner, queue, n, sent, lost, biggest = {}, {}, [], 0, 0, 0, 0
report = time.time() + 10
while True:
    now = time.monotonic()
    while queue and queue[0][0] <= now:
        _, _, s, data, to = heapq.heappop(queue)
        try: s.sendto(data, to)
        except OSError: pass
    wait = min(0.05, max(0, queue[0][0] - now)) if queue else 0.05
    for s in select.select([front, *owner], [], [], wait)[0]:
        try: data, who = s.recvfrom(65536)
        except OSError: continue
        sent += 1; biggest = max(biggest, len(data))
        if s is front:
            if who not in backs:
                b = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); b.bind(("127.0.0.1", 0)); backs[who] = b; owner[b] = who
            out, to = backs[who], ("127.0.0.1", target)
        else: out, to = front, owner[s]
        if rng.random() < loss: lost += 1; continue
        n += 1
        heapq.heappush(queue, (time.monotonic() + max(0, delay + rng.uniform(-jitter, jitter)), n, out, data, to))
    if time.time() > report: report += 10; print(f"packets {sent} lost {lost} clients {len(backs)} biggest {biggest}", flush=True)
