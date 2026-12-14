#if ENEMY_BENCH   // le csproj du mod voit aussi ce dossier : rien ne doit en sortir la-bas
using System;
using System.Collections.Generic;
using System.Numerics;
using MultiplayerMegabonk.Contracts;
using MultiplayerMegabonk.Enemies;

internal static class Bench
{
    private static int _failures;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine($"  [{(ok ? "OK" : "ECHEC")}] {what}");
        if (!ok) _failures++;
    }

    private sealed class World
    {
        public readonly List<EnemySample> Enemies = new List<EnemySample>();
        public readonly HashSet<uint> Killed = new HashSet<uint>();
        private readonly Random _random = new Random(7);
        private uint _nextId = 1;

        public void Spawn(int count)
        {
            for (int i = 0; i < count; i++)
                Enemies.Add(new EnemySample
                {
                    Id = _nextId++, Type = (byte)(i % 20), Flags = i % 50 == 0 ? 1 : 0, Scale = 1f, HpRatio = 1f,
                    Position = new Vector3(_random.Next(-80, 80), 2f, _random.Next(-80, 80))
                });
        }

        public void Kill(int count)
        {
            for (int i = 0; i < count && Enemies.Count > 0; i++)
            {
                int k = _random.Next(Enemies.Count);
                Killed.Add(Enemies[k].Id);
                Enemies.RemoveAt(k);
            }
        }

        /// <summary>Tous courent a 5 m/s vers l'origine puis tournent autour : pire cas, rien n'est immobile.</summary>
        public void Move(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                var flat = new Vector3(e.Position.X, 0, e.Position.Z);
                var dir = flat.Length() > 8f ? -Vector3.Normalize(flat) : Vector3.Normalize(new Vector3(-flat.Z, 0, flat.X) + new Vector3(0.001f, 0, 0));
                e.Position += dir * 5f * dt;
                e.Yaw = MathF.Atan2(dir.X, dir.Z) * 180f / MathF.PI;
                Enemies[i] = e;
            }
        }
    }

    private static void Run(int enemies, double loss, bool churn)
    {
        Console.WriteLine($"--- {enemies} ennemis, latence 100 ms, gigue 30 ms, perte {loss * 100:0} %{(churn ? ", morts et apparitions" : "")}");
        var link = new FakeLink(0.1, 0.03, loss);
        var host = new HostReplicator();
        var mirror = new ClientMirror();
        var world = new World();
        world.Spawn(enemies);

        double now = 100;
        link.Host.OnMessage += (from, channel, data) =>
        {
            if (channel == Channels.Enemies && data.Array[data.Offset] == (byte)EnemyMsg.Ready) host.OnReady(from, data.Array[data.Offset + 1]);
        };
        link.Client.OnMessage += (from, channel, data) =>
        {
            if (!mirror.Receive(now, data)) Check(false, "message illisible");
        };
        mirror.NewWorld();

        const double frame = 1.0 / 60;
        double nextTick = now, worstSecond = 0, second = now + 1;
        long lastBytes = 0;
        var history = new List<(double time, Dictionary<uint, Vector3> positions)>();
        double errorNear = 0, errorFar = 0, maxNear = 0;
        long nearSamples = 0, farSamples = 0;
        var player = new Vector3(0, 2, 0);

        void HostTick()
        {
            if (now < nextTick) return;
            nextTick += HostReplicator.TickInterval;
            host.Tick(now, link.Host, world.Enemies, world.Killed, _ => player);
        }

        for (int i = 0; i < 60 * 20; i++)
        {
            now += frame;
            world.Move((float)frame);
            if (churn && i % 30 == 0 && i < 60 * 17) { world.Kill(8); world.Spawn(8); }
            link.Advance(now);
            mirror.Flush(now, link.Client);
            HostTick();

            var snapshot = new Dictionary<uint, Vector3>();
            foreach (var e in world.Enemies) snapshot[e.Id] = e.Position;
            history.Add((now, snapshot));

            if (now >= second)
            {
                second += 1;
                worstSecond = Math.Max(worstSecond, link.Host.Bytes - lastBytes);
                lastBytes = link.Host.Bytes;
            }

            if (i < 180 || i % 6 != 0) continue;
            double t = mirror.RenderTime(now);
            int h = history.FindLastIndex(x => x.time <= t);
            if (h < 0 || h + 1 >= history.Count) continue;
            var (ta, a) = history[h];
            var (tb, b) = history[h + 1];
            foreach (var e in mirror.Enemies.Values)
            {
                if (!a.TryGetValue(e.Id, out var pa) || !b.TryGetValue(e.Id, out var pb)) continue;
                e.Sample(t, out var shown, out _);
                var truth = Vector3.Lerp(pa, pb, (float)((t - ta) / (tb - ta)));
                float error = Vector3.Distance(shown, truth);
                if (Vector3.Distance(truth, player) < 20f) { errorNear += error; nearSamples++; maxNear = Math.Max(maxNear, error); }
                else { errorFar += error; farSamples++; }
            }
        }

        double average = link.Host.Bytes / 20.0;
        double rate = mirror.SnapshotEntries / 20.0 / Math.Max(1, enemies);

        // fin : plus aucun mouvement, le client doit converger
        for (int i = 0; i < 60 * 4; i++)
        {
            now += frame;
            link.Advance(now);
            mirror.Flush(now, link.Client);
            HostTick();
        }

        double near = nearSamples > 0 ? errorNear / nearSamples : 0, far = farSamples > 0 ? errorFar / farSamples : 0;
        Console.WriteLine($"  debit hote->client : moyen {average / 1000:0.0} Ko/s, pire seconde {worstSecond / 1000:0.0} Ko/s, plus gros message {link.Host.Largest} o");
        Console.WriteLine($"  ecart affiche/reel : proches {near:0.00} m (max {maxNear:0.00}), lointains {far:0.00} m ; {rate:0.0} maj/s par ennemi");

        Check(worstSecond <= 30000, "debit <= 30 Ko/s");
        Check(link.Host.Largest <= Wire.MaxDatagram, "aucun message au-dessus du MTU");
        Check(near < 0.3, "ennemis proches a moins de 30 cm en moyenne");
        bool same = mirror.Enemies.Count == world.Enemies.Count;
        double worstRest = 0;
        foreach (var e in world.Enemies)
        {
            if (!mirror.Enemies.TryGetValue(e.Id, out var m)) { same = false; continue; }
            m.Sample(mirror.RenderTime(now), out var shown, out _);
            worstRest = Math.Max(worstRest, Vector3.Distance(shown, e.Position));
        }
        Check(same, $"meme liste d'ennemis des deux cotes ({mirror.Enemies.Count}/{world.Enemies.Count})");
        Check(worstRest < 0.1, $"positions finales exactes a l'arret (pire ecart {worstRest:0.000} m)");
    }

    private static void Protocol()
    {
        Console.WriteLine("--- degats, coups, changement de monde, paquets invalides");
        var link = new FakeLink(0.05, 0.02, 0.2);
        var host = new HostReplicator();
        var mirror = new ClientMirror();
        var world = new World();
        world.Spawn(10);
        double now = 5;
        var damage = new Dictionary<uint, float>();
        link.Host.OnMessage += (from, channel, data) =>
        {
            if (data.Array[data.Offset] == (byte)EnemyMsg.Ready) { host.OnReady(from, data.Array[data.Offset + 1]); return; }
            if (DamageReader.TryRead(data, out var nonce, out var generation, out var list) && host.Accepts(from, nonce, generation))
                foreach (var (id, amount) in list) damage[id] = damage.GetValueOrDefault(id) + amount;
        };
        link.Client.OnMessage += (from, channel, data) => mirror.Receive(now, data);
        mirror.NewWorld();

        void Step(double seconds)
        {
            double nextTick = now;
            for (double end = now + seconds; now < end; now += 1.0 / 60)
            {
                link.Advance(now);
                mirror.Flush(now, link.Client);
                if (now < nextTick) continue;
                nextTick += HostReplicator.TickInterval;
                host.Tick(now, link.Host, world.Enemies, world.Killed, _ => null);
            }
        }

        Step(2);
        Check(mirror.Synced && mirror.Enemies.Count == 10, "le client recoit les 10 ennemis");
        mirror.AddDamage(3, 12f);
        mirror.AddDamage(3, 8f);
        mirror.AddDamage(999, 5f);
        Step(1);
        Check(damage.Count == 1 && damage.GetValueOrDefault(3u) == 20f, "degats groupes et recus malgre 20 % de perte");
        host.SendHit(link.Host, 1, 7f, Vector3.UnitX);
        Step(1);
        Check(mirror.Hits.Count == 1 && mirror.Hits[0].damage == 7f, "coup transmis au client");

        world.Kill(1);
        Step(1);
        Check(mirror.Enemies.Count == 9 && mirror.Removed.Exists(x => x.killed), "mort synchronisee");

        mirror.Removed.Clear();
        world.Enemies.Clear();
        host.NewWorld();
        Step(1);
        Check(mirror.Enemies.Count == 0 && mirror.Removed.Count == 9, "nouveau monde hote vide : le client efface tout");

        world.Spawn(4);
        Step(1);
        mirror.NewWorld();
        Step(2);
        Check(mirror.Enemies.Count == 4, "client recharge sa scene : il redemande et recoit tout");

        var random = new Random(3);
        bool threw = false;
        for (int i = 0; i < 20000; i++)
        {
            var junk = new byte[random.Next(0, 40)];
            random.NextBytes(junk);
            try
            {
                mirror.Receive(now, new ArraySegment<byte>(junk));
                if (junk.Length > 0) junk[0] = (byte)EnemyMsg.Damage;
                DamageReader.TryRead(new ArraySegment<byte>(junk), out _, out _, out _);
            }
            catch (Exception) { threw = true; }
        }
        Check(!threw, "20000 paquets aleatoires sans exception");
    }

    private static void Spawns()
    {
        Console.WriteLine("--- repartition des spawns");
        Check(SpawnRules.Factor(1.5f, 0) == 1f, "sans joueur distant : facteur 1");
        Check(SpawnRules.Factor(1f, 3) == 1f, "EnnemisParJoueur = 1 : total inchange");
        Check(SpawnRules.Factor(1.5f, 1) == 1.5f && SpawnRules.Factor(1.5f, 3) == 2.5f, "1,5 : x1,5 a deux, x2,5 a quatre");
        Check(SpawnRules.Factor(float.NaN, 1) == 1f && SpawnRules.Factor(100f, 1) == 4f, "config absurde bornee");
        var target = new Vector3(100, 0, 0);
        var players = new List<Vector3> { Vector3.Zero, target };
        Check(SpawnRules.Acceptable(new Vector3(130, 3, 0), target, players, 20f), "point dans l'anneau accepte");
        Check(!SpawnRules.Acceptable(new Vector3(130, 60, 0), target, players, 20f), "toit / falaise refuse");
        Check(!SpawnRules.Acceptable(new Vector3(10, 0, 0), target, players, 20f), "trop pres d'un autre joueur refuse");
    }

    private static int Main()
    {
        Run(300, 0.05, false);
        Run(300, 0.05, true);
        Run(500, 0.05, true);
        Run(100, 0.15, false);
        Protocol();
        Spawns();
        Console.WriteLine(_failures == 0 ? "TOUT EST OK" : $"{_failures} ECHEC(S)");
        return _failures == 0 ? 0 : 1;
    }
}
#endif
