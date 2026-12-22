"""
Alibi - teste shtese (jo ne PBT/GDD).
Modeli ndertohet nga te dhenat reale te LevelCards.cs @ feature/final 269d4d1.
"""
import itertools, random, collections

EDGES = [("HO","SA"),("HO","KU"),("HO","SH"),("SA","BI"),("SA","DN"),
         ("KU","DN"),("SH","KO"),("KO","ZY"),("SH","BO")]

ROOMS_L1 = ["HO","SA","KU","DN","BI"]
ROOMS_L2 = ["HO","SA","BI","KU","DN","SH","KO"]
ROOMS_L4 = ["HO","SA","BI","KU","DN","SH","KO","ZY","BO"]

CARDS = {
 1: dict(rooms=ROOMS_L1, use_graph=False, secret=None, hours=3, budget=12, par=5,
         suspects=["A","B","D","E"], crime_room="BI", crime_t=1, culprit="D",
         truth={"A":["KU","SA","DN"], "B":["HO","SA","SA"],
                "D":["DN","BI","HO"], "E":["SA","SA","KU"]}),
 2: dict(rooms=ROOMS_L2, use_graph=True, secret=None, hours=4, budget=12, par=6,
         suspects=["A","B","D","E","F"], crime_room="KO", crime_t=2, culprit="E",
         truth={"A":["KU","KU","DN","DN"], "B":["KU","HO","SA","SA"],
                "D":["SA","SA","HO","HO"], "E":["HO","SH","KO","KO"],
                "F":["KU","HO","HO","SA"]}),
 3: dict(rooms=ROOMS_L2, use_graph=True, secret=None, hours=5, budget=11, par=9,
         suspects=["A","B","D","E","F"], crime_room="BI", crime_t=2, culprit="E",
         truth={"A":["HO","SH","KO","KO","SH"], "B":["HO","SH","SH","HO","HO"],
                "D":["SH","SH","HO","KU","KU"], "E":["SA","SA","BI","BI","SA"],
                "F":["KO","SH","KO","KO","KO"]}),
 4: dict(rooms=ROOMS_L4, use_graph=True, secret=("BI","ZY"), hours=5, budget=16, par=14,
         suspects=["A","B","D","E","F","G"], crime_room="ZY", crime_t=2, culprit="F",
         truth={"A":["KU","HO","SA","SA","HO"], "B":["DN","SA","SA","SA","DN"],
                "D":["HO","SH","KO","KO","SH"], "E":["SA","BI","SA","HO","SH"],
                "F":["SA","BI","ZY","KO","SH"], "G":["ZY","ZY","KO","SH","HO"]}),
 5: dict(rooms=ROOMS_L4, use_graph=True, secret=("BI","ZY"), hours=5, budget=9, par=5,
         suspects=["A","B","D","E","F","G"], crime_room="BO", crime_t=3, culprit="B",
         truth={"A":["KU","HO","SA","DN","KU"], "B":["SA","HO","SH","BO","SH"],
                "D":["ZY","KO","SH","HO","HO"], "E":["BI","SA","SA","HO","SA"],
                "F":["DN","DN","KU","KU","DN"], "G":["KO","ZY","ZY","KO","KO"]}),
}

def adj(rooms, secret=None, secret_active=False):
    a = {r: {r} for r in rooms}
    for x, y in EDGES:
        if x in a and y in a:
            a[x].add(y); a[y].add(x)
    if secret and secret_active and secret[0] in a and secret[1] in a:
        a[secret[0]].add(secret[1]); a[secret[1]].add(secret[0])
    return a

def check_card(n, c):
    out = []
    A_off = adj(c["rooms"], c["secret"], False)
    A_on  = adj(c["rooms"], c["secret"], True)

    # R01 - cdo i dyshuar ne saktesisht nje dhome per cdo ore
    for s in c["suspects"]:
        p = c["truth"][s]
        assert len(p) == c["hours"], f"K{n} {s}: {len(p)} ore, pritej {c['hours']}"
        for r in p:
            assert r in c["rooms"], f"K{n} {s}: dhoma {r} s'eshte ne kete rast"
    out.append(("R01", "OK", f"{len(c['suspects'])} te dyshuar x {c['hours']} ore, te gjitha dhomat valide"))

    # R02 - levizja respekton grafin
    if not c["use_graph"]:
        out.append(("R02", "N/A", "useGraph=false ne kete karte"))
    else:
        bad_off, bad_on = [], []
        for s in c["suspects"]:
            p = c["truth"][s]
            for t in range(len(p) - 1):
                if p[t+1] not in A_off[p[t]]:
                    bad_off.append(f"{s} {p[t]}->{p[t+1]} @t{t}")
                if p[t+1] not in A_on[p[t]]:
                    bad_on.append(f"{s} {p[t]}->{p[t+1]} @t{t}")
        if not bad_off:
            out.append(("R02", "OK", "cdo levizje eshte ne graf pa kalimin e fshehte"))
        elif not bad_on:
            out.append(("R02", "OK*", "valide VETEM me kalimin e fshehte aktiv: " + "; ".join(bad_off)))
        else:
            out.append(("R02", "DESHTOI", "; ".join(bad_on)))

    # R09 - fajtori ndodhet ne crimeRoom ne crimeTime
    cp = c["truth"][c["culprit"]][c["crime_t"]]
    ok = cp == c["crime_room"]
    out.append(("R09", "OK" if ok else "DESHTOI",
                f"{c['culprit']} @t{c['crime_t']} = {cp}, pritej {c['crime_room']}"))

    # Unicitet ne nivel te te vertetes: a ishte dikush tjeter aty?
    others = [s for s in c["suspects"]
              if s != c["culprit"] and c["truth"][s][c["crime_t"]] == c["crime_room"]]
    out.append(("UNIK", "OK" if not others else "PARALAJMERIM",
                "asnje tjeter ne vendkrim" if not others else "edhe: " + ",".join(others)))
    return out

def path_count(rooms, hours, secret=None, secret_active=False):
    A = adj(rooms, secret, secret_active)
    cnt = {r: 1 for r in rooms}
    for _ in range(hours - 1):
        nxt = collections.defaultdict(int)
        for r, v in cnt.items():
            for q in A[r]:
                nxt[q] += v
        cnt = nxt
    return sum(cnt.values())

def guess_rate(c, trials, rng):
    """R09 hequr: fiton kushdo qe qellon person+dhome+ore sakte."""
    hit = 0
    S, R, H = c["suspects"], c["rooms"], c["hours"]
    for _ in range(trials):
        if (rng.choice(S) == c["culprit"] and rng.choice(R) == c["crime_room"]
                and rng.randrange(H) == c["crime_t"]):
            hit += 1
    return hit

if __name__ == "__main__":
    rng = random.Random(20261222)
    print("=" * 72)
    print("TEST 1 - VALIDIMI I TE DHENAVE TE KARTAVE (R01 / R02 / R09)")
    print("=" * 72)
    for n in sorted(CARDS):
        print(f"\nKarta {n}:")
        for rule, status, msg in check_card(n, CARDS[n]):
            print(f"   {rule:<5} {status:<12} {msg}")

    print("\n" + "=" * 72)
    print("TEST 2 - MADHESIA E HAPESIRES SE KERKIMIT")
    print("=" * 72)
    print(f"{'Karta':<7}{'Dhoma':<7}{'Ore':<6}{'Te dysh.':<10}{'Rruge/person':<14}{'Konfigurime totale'}")
    for n in sorted(CARDS):
        c = CARDS[n]
        if c["use_graph"]:
            pc = path_count(c["rooms"], c["hours"], c["secret"], False)
        else:
            pc = len(c["rooms"]) ** c["hours"]
        total = pc ** len(c["suspects"])
        print(f"{n:<7}{len(c['rooms']):<7}{c['hours']:<6}{len(c['suspects']):<10}{pc:<14,}{total:.3e}")

    print("\n" + "=" * 72)
    print("TEST 3 - STRES: HAMENDJE E RASTESISHME PA PROVA (R09 i hequr)")
    print("=" * 72)
    N = 1_000_000
    print(f"{'Karta':<7}{'Kombinime':<12}{'Teorike 1/n':<14}{'E matur':<12}{'Fitore/1M'}")
    for n in sorted(CARDS):
        c = CARDS[n]
        combos = len(c["suspects"]) * len(c["rooms"]) * c["hours"]
        hits = guess_rate(c, N, rng)
        print(f"{n:<7}{combos:<12}{1/combos:<14.6f}{hits/N:<12.6f}{hits}")
