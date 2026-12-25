using System;
using System.Collections.Generic;
using System.Linq;
using MarlowBay.Core;

/// <summary>Jeu en ligne : codes, relais, messages, lissage des mouvements.</summary>
static class NetTests
{
    sealed class Fake : Link { public readonly List<byte[]> Got = new List<byte[]>(); public bool Dropped; public override void Send(byte[] d) => Got.Add(d); public override void Drop() => Dropped = true; public byte[] Last(byte kind) => Got.LastOrDefault(g => g[0] == kind); public int Num(byte kind) => Got.Count(g => g[0] == kind); }
    static void Is(bool ok, string why) { if (!ok) throw new Exception(why); }
    static Fake Enter(Relay r, string code, double now = 0, bool fire = false) { var l = new Fake(); r.Open(l, now); r.Receive(l, Wire.Greet(code, 7, fire), now); return l; }
    static Snap Car(double t, float x, float v) => new Snap { T = (uint)(t * 1000), X = x, Y = 3, Z = 5, Car = 2, CarId = 77, Paint = 3, Qw = 1, Vx = v, Speed = v, CarHealth = 88, Health = 64, Gas = .5f, Steer = -.25f, Outfit = 1, Weapon = 2, Yaw = 90 };

    public static void All(Action<string, Action> test)
    {
        test("en ligne : codes Wi-Fi aller-retour, fautes de frappe repérées", () =>
        {
            foreach (var ip in new[] { "192.168.1.23", "192.168.0.1", "192.168.255.254", "10.0.0.7", "10.214.3.99", "172.20.10.2", "172.16.0.1", "172.31.255.9" }) { var c = Codes.Wifi(ip); Is(c != null && Codes.Address(c) == ip && !Codes.IsNet(c), ip + " -> " + c); } foreach (var ip in new[] { "8.8.8.8", "172.32.0.1", "192.169.1.1", "::1", "", null, "300.1.1.1", "10.1.1" }) Is(Codes.Wifi(ip) == null, "accepté " + ip);
            var good = Codes.Wifi("192.168.1.23"); int missed = 0, tried = 0; for (int i = 0; i < 4; i++) foreach (char s in Codes.Signs) { if (good[i] == s) continue; tried++; if (Codes.Address(good.Substring(0, i) + s + good.Substring(i + 1)) != null) missed++; } Is(missed < tried * .1, $"{missed} fautes passées sur {tried}"); foreach (var c in new[] { "ABCO", "A", "ABCDE", "abcd", "" }) Is(Codes.Address(c) == null, "code " + c);
        });
        test("en ligne : surnoms toujours valides", () => { var seen = new HashSet<string>(); for (int i = 0; i < Nick.Count; i++) Is(seen.Add(Nick.Of(i)) && Nick.Of(i).Length <= 17, Nick.Of(i)); Is(Nick.Of(-1) != null && Nick.Of(65535) != null, "hors bornes"); });
        test("en ligne : salon, arrivée, départ, hôte de remplacement", () =>
        {
            int n = 0; var r = new Relay(() => "ROOM" + "ABCDEFGH"[n++], 3); var a = Enter(r, "", 0, true); var w = a.Last(Wire.Welcome); Is(w[1] == a.Id && w[2] == a.Id && w[3] == 1, "accueil"); var b = Enter(r, "ROOMA"); Is(b.Last(Wire.Welcome)[2] == a.Id && b.Last(Wire.Welcome)[3] == 1 && a.Last(Wire.Joined)[1] == b.Id, "arrivée"); var c = Enter(r, "ROOMA");
            r.Receive(a, new byte[] { Wire.All, 42, 9 }, 1); Is(b.Last(Wire.All).SequenceEqual(new byte[] { Wire.All, (byte)a.Id, 42, 9 }) && c.Num(Wire.All) == 1 && a.Num(Wire.All) == 0, "diffusion"); r.Receive(a, new byte[] { Wire.One, (byte)c.Id, 43 }, 1); Is(c.Last(Wire.All)[2] == 43 && b.Num(Wire.All) == 1, "message direct");
            r.Close(a); Is(b.Last(Wire.Left)[1] == a.Id && b.Last(Wire.Host)[1] == b.Id && c.Last(Wire.Host)[1] == b.Id, "nouvel hôte"); r.Close(b); r.Close(c); Is(r.Rooms == 0, "salon vide gardé");
        });
        test("en ligne : partie pleine, code inconnu, vieille version, serveur chargé", () =>
        {
            int n = 0; var r = new Relay(() => "ROOM" + "ABCDEFGH"[n++], 2); Enter(r, ""); for (int i = 1; i < 8; i++) Is(Enter(r, "ROOMA").Num(Wire.Welcome) == 1, "place " + i); var x = Enter(r, "ROOMA"); Is(x.Last(Wire.Refused)[1] == Wire.Full && x.Dropped, "neuvième"); Is(Enter(r, "ZZZZZ").Last(Wire.Refused)[1] == Wire.Unknown, "code inconnu");
            var old = new Fake(); r.Open(old, 0); r.Receive(old, new byte[] { Wire.Hello, 0, 0, 0, 0, 0, 0 }, 0); Is(old.Last(Wire.Refused)[1] == Wire.OldGame, "version"); Enter(r, ""); Is(Enter(r, "").Last(Wire.Refused)[1] == Wire.Busy, "trop de salons"); Is(r.Players == 9, r.Players + " joueurs");
        });
        test("en ligne : les abus sont contenus (débit, taille, silence, octets au hasard)", () =>
        {
            var r = new Relay(() => "ROOMA", 4); var a = Enter(r, ""); var b = Enter(r, "ROOMA"); for (int i = 0; i < 1000; i++) r.Receive(a, new byte[] { Wire.All, 1 }, i * .001); int got = b.Num(Wire.All); Is(got >= 60 && got < 120, got + " messages passés sur 1000"); r.Receive(a, new byte[Wire.MaxBytes + 1], 2); Is(a.Dropped && b.Last(Wire.Left)[1] == a.Id, "message géant");
            r.Sweep(19); Is(!b.Dropped, "écarté trop tôt"); r.Sweep(21); Is(b.Dropped && r.Rooms == 0, "muet gardé"); var mute = new Fake(); r.Open(mute, 30); r.Sweep(37); Is(mute.Dropped, "jamais présenté"); var rng = new Rng(5); for (int k = 0; k < 300; k++) { var z = new Fake(); r.Open(z, 40); for (int j = 0; j < 6; j++) { var d = new byte[rng.Range(0, 40)]; for (int i = 0; i < d.Length; i++) d[i] = (byte)rng.Range(0, 256); r.Receive(z, d, 40); } r.Close(z); } Is(r.Rooms == 0, "salons fantômes");
        });
        test("en ligne : états relus à l'identique, abîmés refusés", () =>
        {
            var s = Car(12.5, 100, 20); var d = s.Pack(); Is(d.Length < 64, d.Length + " octets"); Is(d[0] == Talk.State && Snap.Read(d.AsSpan(1), 20, 5, 9, out var t), "lecture"); Snap.Read(d.AsSpan(1), 20, 5, 9, out t); Is(t.T == s.T && t.X == s.X && Math.Abs(t.Vx - 20) < .01f && t.CarId == 77 && t.CarHealth == 88 && Math.Abs(t.Steer + .25f) < .001f && Math.Abs(t.Yaw - 90) < .01f, "valeurs");
            for (int n = 0; n < d.Length - 1; n++) Is(!Snap.Read(d.AsSpan(1, n), 20, 5, 9, out _), "tronqué à " + n); Is(!Snap.Read(d.AsSpan(1), 1, 5, 9, out _) && !Snap.Read(d.AsSpan(1), 20, 1, 9, out _) && !Snap.Read(d.AsSpan(1), 20, 5, 1, out _), "rangs inconnus"); var bad = s; bad.X = float.NaN; Is(!Snap.Read(bad.Pack().AsSpan(1), 20, 5, 9, out _), "NaN"); bad = s; bad.X = 1e8f; Is(!Snap.Read(bad.Pack().AsSpan(1), 20, 5, 9, out _), "hors carte");
            var rng = new Rng(9); for (int k = 0; k < 20000; k++) { var q = (byte[])d.Clone(); for (int j = 0; j < 4; j++) q[rng.Range(1, q.Length)] = (byte)rng.Range(0, 256); if (Snap.Read(q.AsSpan(1), 20, 5, 9, out var u)) Is(float.IsFinite(u.X + u.Y + u.Z + u.Qx + u.Vx) && Math.Abs(u.X) <= Snap.Edge && u.Car <= 20, "valeur folle"); }
        });
        test("en ligne : mouvement fluide malgré un réseau irrégulier", () =>
        {
            var rng = new Rng(3); var k = new Track(); var mail = new Queue<(double at, Snap s)>(); double last = 0; for (double t = 0; t < 20; t += 1 / 15.0) { last = Math.Max(last, t + .06 + rng.Value() * .09 + (rng.Chance(.03f) ? .15 : 0)); mail.Enqueue((last, Car(t + 500, (float)(t * 30), 30))); }
            float prev = float.NaN; double worst = 0, lag = 0; int n = 0; for (double now = 0; now < 19; now += 1 / 60.0) { while (mail.Count > 0 && mail.Peek().at <= now) k.Add(mail.Dequeue().s, now); if (!k.Sample(now, out var s) || now < 3) { prev = s.X; continue; } float step = s.X - prev; prev = s.X; Is(step > -.05f, "recule de " + step); worst = Math.Max(worst, Math.Abs(step - .5)); lag += now * 30 - s.X; n++; } Is(worst < .45, $"à-coup de {worst:0.00} m"); Is(lag / n / 30 < .6, $"retard {lag / n / 30:0.00} s"); Console.WriteLine($"      retard moyen {lag / n / 30 * 1000:0} ms, plus gros écart {worst * 100:0} cm par image");
        });
        test("en ligne : silence prolongé puis arrêt, téléportation franche", () =>
        {
            var k = new Track(); for (int i = 0; i < 30; i++) k.Add(Car(i / 15.0, i * 2, 30), i / 15.0); k.Sample(2.2, out var a); k.Sample(6, out var b); k.Sample(9, out var c); Is(b.X == c.X && b.X < 58 + 30 * Track.Reach + .1f && b.Vx == 0, "continue sans nouvelles"); k.Add(Car(9.5, 3000, 0), 9.5); k.Sample(9.6, out var d); Is(d.X == 3000, "glisse au lieu de sauter : " + d.X);
        });
    }
}
