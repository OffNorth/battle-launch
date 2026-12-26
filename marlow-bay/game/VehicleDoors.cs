using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>
    /// Portières avant qui s'ouvrent. Les modèles sont d'une seule pièce : la portière est découpée dans la carrosserie la première fois
    /// qu'on l'ouvre, puis tourne sur ses gonds ; refermée, le véhicule reprend son maillage d'origine.
    /// </summary>
    public sealed partial class Vehicle
    {
        /// <summary>Emprise d'une portière, repère de dessin (z vers l'avant) : avant, arrière, bas, ceinture, haut, et recul du montant de pare-brise entre la ceinture et le haut.</summary>
        struct Gate { public float Front, Back, Sill, Belt, Top, Lean, Wide, WideTop; }
        sealed class Cut { public ArrayMesh Body, Cabin; public readonly ArrayMesh[] Door = new ArrayMesh[2], Glass = new ArrayMesh[2]; }
        /// <summary>Habitacle de chaque modèle détaillé : pied et haut du montant de pare-brise, ceinture, toit.</summary>
        static readonly Dictionary<string, (float Z0, float Y0, float Z1, float Y1)> posts = new(); static readonly Dictionary<string, Cut> cuts = new();
        readonly Node3D[] gates = new Node3D[2]; readonly float[] swing = new float[2], ajar = new float[2]; Cut cut;
        /// <summary>Y a-t-il des portières à ouvrir ? Pas sur les motos, les bateaux, les buggys, les autobus ni les aéronefs.</summary>
        public bool HasDoors => Spec.Class is VehicleClass.Compact or VehicleClass.Sports or VehicleClass.Super or VehicleClass.Suv or VehicleClass.Truck or VehicleClass.Police or VehicleClass.Van or VehicleClass.Pickup or VehicleClass.Classic;
        Gate DoorOf()
        {
            float L = Spec.Length, W = Spec.Width, H = Spec.Height, R = Spec.WheelRadius, a = L * .31f - R * 1.16f - .10f; var g = new Gate { Front = a, Back = -L * .045f, Sill = .30f, Belt = H * .6f, Top = H * .94f, Wide = W * .36f, WideTop = W * .27f };
            switch (Spec.Class)
            {
                case VehicleClass.Sports: g.Back = -L * .10f; g.Sill = .24f; break; case VehicleClass.Super: g.Back = -L * .115f; g.Sill = .24f; break; case VehicleClass.Suv: g.Back = -L * .035f; g.Sill = .42f; break; case VehicleClass.Classic: g.Front = a - .03f; g.Back = -L * .05f; g.Belt = H * .56f; break;
                case VehicleClass.Pickup: g.Front = a - .02f; g.Back = -L * .075f; g.Sill = .44f; g.Belt = H * .56f; break; case VehicleClass.Van: g.Front = a + .02f; g.Back = L * .035f; g.Sill = .36f; g.Belt = H * .55f; break; case VehicleClass.Truck: g.Front = L * .405f; g.Back = L * .25f + .16f; g.Sill = .98f; g.Belt = R + 1.22f; g.Top = R + 1.95f; break;
            }
            if (posts.TryGetValue(Spec.Id, out var p)) { g.Belt = p.Y0; g.Top = Mathf.Lerp(p.Y0, p.Y1, .945f); g.Front = Mathf.Max(g.Front, 0); g.Lean = Mathf.Max(0, (Mathf.Min(g.Front, p.Z0) - p.Z1) / (p.Y1 - p.Y0)); if (p.Z0 < g.Front) g.Lean = (g.Front - p.Z1) / (p.Y1 - p.Y0); } if (Art.Rich && Mold.Of(Spec.Id) is { } m) { g.Back = m.Back; if (Spec.Class != VehicleClass.Truck) g.Sill = Mathf.Max(.24f, Spec.WheelRadius * .95f); g.Wide = m.Ab - .16f; g.WideTop = m.At - .10f; g.Belt = m.Yb; g.Top = m.Yt + .01f; } return g;
        }
        /// <summary>Poignée d'une portière et place debout juste à côté, dans le repère du véhicule (avant = -z). side : -1 à gauche, 1 à droite.</summary>
        public Vector3 Beside(int side, float gap = .62f) { float z = Seat.Position.Z; if (HasDoors) { var g = DoorOf(); z = -Mathf.Lerp(g.Back, g.Front, .3f); } return new Vector3(side * (Spec.Width * .5f + gap), 0, z); }
        public Vector3 Latch(int side) { var g = DoorOf(); return new Vector3(side * Spec.Width * .5f, g.Belt - .12f, -g.Back - .12f); }
        /// <summary>Demande l'ouverture (0 à 1) d'une portière ; elle y va à son rythme.</summary>
        public void Swing(int side, float open) { if (HasDoors) ajar[side < 0 ? 0 : 1] = open; }
        public float Opening(int side) => swing[side < 0 ? 0 : 1];
        public void SlamDoors() { ajar[0] = ajar[1] = swing[0] = swing[1] = 0; Shut(); }
        void Shut() { if (gates[0] == null && gates[1] == null) return; for (int i = 0; i < 2; i++) { if (gates[i] != null && IsInstanceValid(gates[i])) gates[i].QueueFree(); gates[i] = null; } if (IsInstanceValid(body)) body.Mesh = own ?? Shape().body; if (cabin is MeshInstance3D c && IsInstanceValid(c)) c.Mesh = Shape().cabin; Rejoin(); }
        void Doors(float dt)
        {
            bool any = false; for (int i = 0; i < 2; i++)
            {
                if (swing[i] == 0 && ajar[i] == 0) continue; if (swing[i] == 0) Sfx.TakeNear("dooropen", GlobalPosition, .45f, 30); swing[i] = Mathf.MoveToward(swing[i], ajar[i], dt * (ajar[i] > swing[i] ? 3.2f : 4.2f)); if (swing[i] == 0 && ajar[i] == 0) Sfx.TakeNear("doorshut", GlobalPosition, .65f, 35); else any = true;
                if (gates[i] == null) Open(i); if (gates[i] != null) { float s = swing[i], e = s * s * (3 - 2 * s); gates[i].Rotation = new Vector3(0, (i == 0 ? -1 : 1) * Mathf.DegToRad(66) * e, 0); }
            }
            if (!any && (gates[0] ?? gates[1]) != null) Shut();
        }
        void Open(int side)
        {
            var g = DoorOf(); int q = side == 0 ? -1 : 1; var hinge = new Vector3(q * (Spec.Width * .5f - .05f), 0, -g.Front); var n = gates[side] = new Node3D { Name = "Door", Position = hinge }; parts.AddChild(n);
            if (!Art.Rich) { var k = new MeshKit(); float h = g.Belt - g.Sill, l = g.Front - g.Back; k.Box(new Vector3(-q * .01f, g.Sill + h * .5f, -l * .5f), new Vector3(.07f, h, l), Catalog.Paints[Paint % 8]); k.Box(new Vector3(-q * .05f, g.Sill + h * .5f, -l * .5f), new Vector3(.03f, h * .8f, l * .9f), 0x1A1D20); n.AddChild(new MeshInstance3D { Mesh = k.Build() }); var hole = new MeshKit(); hole.Box(new Vector3(q * .055f, g.Sill + h * .5f, -l * .5f), new Vector3(.02f, h * .94f, l * .94f), 0x0C0D0F); var dark = new MeshInstance3D { Mesh = hole.Build(), TopLevel = false }; var holder = new Node3D { Position = hinge }; parts.AddChild(holder); holder.AddChild(dark); n.TreeExiting += holder.QueueFree; return; }
            if (own != null || !cuts.TryGetValue(Spec.Id, out cut)) { cut = Slice(g); if (own == null) cuts[Spec.Id] = cut; }
            body.Mesh = cut.Body; if (cabin is MeshInstance3D cab) cab.Mesh = cut.Cabin; var bits = new List<MeshInstance3D>(); foreach (var m in new[] { cut.Door[side], cut.Glass[side] }) { if (m == null || m.GetSurfaceCount() == 0) continue; var i = new MeshInstance3D { Mesh = m, Position = -hinge, VisibilityRangeEnd = Close }; n.AddChild(i); bits.Add(i); if (m == cut.Door[side]) i.SetSurfaceOverrideMaterial(0, coat); else if (Shape().cabin.SurfaceGetMaterial(0) == m.SurfaceGetMaterial(0)) i.SetSurfaceOverrideMaterial(0, coat); }
            // L'autre portière est découpée aussi : tant qu'elle est fermée, on la repose à sa place.
            int o = 1 - side; if (gates[o] == null) { var other = new Node3D { Name = "Closed", Position = new Vector3(-hinge.X, 0, hinge.Z) }; parts.AddChild(other); gates[o] = other; foreach (var m in new[] { cut.Door[o], cut.Glass[o] }) if (m != null && m.GetSurfaceCount() > 0) { var i = new MeshInstance3D { Mesh = m, Position = -other.Position, VisibilityRangeEnd = Close }; other.AddChild(i); if (m.SurfaceGetMaterial(0) == Shape().body.SurfaceGetMaterial(0)) i.SetSurfaceOverrideMaterial(0, coat); } } Rejoin();
        }
        /// <summary>La teinte propre au véhicule est posée sur la première matière de chaque morceau.</summary>
        void Rejoin() { if (coat == null) return; foreach (var i in painted) if (IsInstanceValid(i) && i.GetSurfaceOverrideMaterialCount() > 0) i.SetSurfaceOverrideMaterial(0, coat); }

        // ---- Découpe ------------------------------------------------------------
        Cut Slice(Gate g)
        {
            var c = new Cut(); var sh = Shape(); (c.Body, c.Door[0], c.Door[1]) = Carve(own ?? sh.body, g, Mold.Of(Spec.Id) != null); if (sh.cabin != null) (c.Cabin, c.Glass[0], c.Glass[1]) = Carve(sh.cabin, g, true); return c;
        }
        /// <summary>Position signée par rapport aux plans qui bordent la portière du côté q ; positive à l'intérieur.</summary>
        static float Plane(int k, int q, Vector3 p, Gate g, bool cab)
        {
            p.Z = -p.Z; float up = Mathf.Max(0, p.Y - g.Belt); switch (k)
            {
                case 0: return p.Y - g.Sill; case 1: return g.Top - p.Y; case 2: return p.Z - g.Back; case 3: return g.Front - (cab ? g.Lean * up : 0) - p.Z;
                default: return p.X * q - (cab ? Mathf.Lerp(g.Wide + .03f, g.WideTop, Mathf.Clamp(up / Mathf.Max(.1f, g.Top - g.Belt), 0, 1)) : g.Wide);
            }
        }
        struct Corner { public Vector3 P, N; public Vector2 U; public Color C; public float[] D; public static Corner Mix(Corner a, Corner b, float t) => new() { P = a.P.Lerp(b.P, t), N = a.N.Lerp(b.N, t).Normalized(), U = a.U.Lerp(b.U, t), C = a.C.Lerp(b.C, t), D = t < .5f ? a.D : b.D }; }
        sealed class Heap { public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> U = new(); public readonly List<Color> C = new(); public readonly List<float> D = new(); public readonly List<int> I = new(); public int[] Map; public int Add(Corner c) { V.Add(c.P); N.Add(c.N); U.Add(c.U); C.Add(c.C); if (c.D != null) D.AddRange(c.D); return V.Count - 1; } }
        /// <summary>Sépare un maillage en trois : le reste, la portière gauche, la portière droite.</summary>
        static (ArrayMesh rest, ArrayMesh left, ArrayMesh right) Carve(ArrayMesh src, Gate g, bool cab)
        {
            var res = new[] { new ArrayMesh(), new ArrayMesh(), new ArrayMesh() }; for (int s = 0; s < src.GetSurfaceCount(); s++)
            {
                var a = src.SurfaceGetArrays(s); var v = (Vector3[])a[(int)Mesh.ArrayType.Vertex]; var n = (Vector3[])a[(int)Mesh.ArrayType.Normal]; var u = a[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.Nil ? null : (Vector2[])a[(int)Mesh.ArrayType.TexUV]; var c = a[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : (Color[])a[(int)Mesh.ArrayType.Color]; var d = a[(int)Mesh.ArrayType.Custom0].VariantType == Variant.Type.Nil ? null : (float[])a[(int)Mesh.ArrayType.Custom0]; int per = d == null ? 0 : d.Length / v.Length;
                var ix = a[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? null : (int[])a[(int)Mesh.ArrayType.Index]; int count = ix?.Length ?? v.Length; var heaps = new[] { new Heap(), new Heap(), new Heap() }; foreach (var h in heaps) { h.Map = new int[v.Length]; Array.Fill(h.Map, -1); }
                Corner At(int i) => new() { P = v[i], N = n[i], U = u == null ? Vector2.Zero : u[i], C = c == null ? Colors.White : c[i], D = d == null ? null : d[(i * per)..(i * per + per)] }; int Put(Heap h, int i) => h.Map[i] >= 0 ? h.Map[i] : h.Map[i] = h.Add(At(i)); void Fan(Heap h, List<Corner> p) { if (p.Count < 3) return; int o = h.Add(p[0]); for (int i = 1; i < p.Count; i++) h.Add(p[i]); for (int i = 1; i + 1 < p.Count; i++) { h.I.Add(o); h.I.Add(o + i); h.I.Add(o + i + 1); } }
                for (int t = 0; t < count; t += 3)
                {
                    int i0 = ix == null ? t : ix[t], i1 = ix == null ? t + 1 : ix[t + 1], i2 = ix == null ? t + 2 : ix[t + 2]; int q = v[i0].X + v[i1].X + v[i2].X < 0 ? -1 : 1; bool outside = false, inside = true; for (int k = 0; k < 5 && !outside; k++) { float x = Plane(k, q, v[i0], g, cab), y = Plane(k, q, v[i1], g, cab), z = Plane(k, q, v[i2], g, cab); if (x <= 0 && y <= 0 && z <= 0) outside = true; if (x < 0 || y < 0 || z < 0) inside = false; }
                    if (outside || inside) { var h = heaps[outside ? 0 : q < 0 ? 1 : 2]; h.I.Add(Put(h, i0)); h.I.Add(Put(h, i1)); h.I.Add(Put(h, i2)); continue; }
                    var poly = new List<Corner> { At(i0), At(i1), At(i2) }; for (int k = 0; k < 5 && poly.Count > 2; k++) { var keep = new List<Corner>(); var drop = new List<Corner>(); for (int i = 0; i < poly.Count; i++) { var A = poly[i]; var B = poly[(i + 1) % poly.Count]; float x = Plane(k, q, A.P, g, cab), y = Plane(k, q, B.P, g, cab); (x >= 0 ? keep : drop).Add(A); if (x >= 0 != y >= 0) { var m = Corner.Mix(A, B, x / (x - y)); keep.Add(m); drop.Add(m); } } Fan(heaps[0], drop); poly = keep; } Fan(heaps[q < 0 ? 1 : 2], poly);
                }
                for (int k = 0; k < 3; k++)
                {
                    var h = heaps[k]; if (h.I.Count == 0) continue; if (k > 0)
                    {   // Envers de la tôle : une garniture sombre, sinon la portière ouverte serait transparente de l'intérieur.
                        int m = h.V.Count, tris = h.I.Count; for (int i = 0; i < m; i++) { h.V.Add(h.V[i] - h.N[i] * .035f); h.N.Add(-h.N[i]); h.U.Add(h.U[i]); h.C.Add(new Color(.05f, .053f, .058f, .8f)); } if (per > 0) for (int i = 0; i < m; i++) for (int j = 0; j < per; j++) h.D.Add(j == 0 ? MeshKit.Pack(Dash10) : 0); if (s == 0) for (int i = 0; i < tris; i += 3) { h.I.Add(h.I[i] + m); h.I.Add(h.I[i + 2] + m); h.I.Add(h.I[i + 1] + m); }
                    }
                    var o = new Godot.Collections.Array(); o.Resize((int)Mesh.ArrayType.Max); o[(int)Mesh.ArrayType.Vertex] = h.V.ToArray(); o[(int)Mesh.ArrayType.Normal] = h.N.ToArray(); if (u != null) o[(int)Mesh.ArrayType.TexUV] = h.U.ToArray(); if (c != null) o[(int)Mesh.ArrayType.Color] = h.C.ToArray(); if (d != null) o[(int)Mesh.ArrayType.Custom0] = h.D.ToArray(); o[(int)Mesh.ArrayType.Index] = h.I.ToArray();
                    res[k].AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, o, null, null, (Mesh.ArrayFormat)((long)src.SurfaceGetFormat(s) & 0xFFFL << (int)Mesh.ArrayFormat.FormatCustomBase)); res[k].SurfaceSetMaterial(res[k].GetSurfaceCount() - 1, src.SurfaceGetMaterial(s));
                }
            }
            return (res[0], res[1], res[2]);
        }
    }
}
