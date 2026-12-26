using System;
using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Voiture fantôme : le meilleur tour est gardé dans un petit fichier et rejoué, transparent, à côté du joueur.</summary>
    public sealed class Ghost
    {
        const float Every = .2f; const int Most = 1500; readonly Game g; string id = ""; readonly List<(Vector3 p, Quaternion q)> now = new(), best = new(); public float Best { get; private set; } float t, next; MeshInstance3D body; public bool Shown => body != null && GodotObject.IsInstanceValid(body) && body.Visible; public int Length => best.Count; public Vector3 At => Shown ? body.GlobalPosition : Vector3.Zero;
        public Ghost(Game g) => this.g = g; static string File(string id) => $"user://ghost_{id}.bin";
        public void Begin(string course, Vehicle v)
        {
            Stop(); id = course; t = next = 0; now.Clear(); Load(); if (v?.Shell == null || best.Count < 5) return; var m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(.25f, .9f, .85f, .3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            body = new MeshInstance3D { Mesh = v.Shell, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "Ghost", PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off }; g.AddChild(body); body.GlobalTransform = new Transform3D(new Basis(best[0].q), best[0].p);
        }
        /// <summary>Avance (négative) ou retard en secondes sur le meilleur tour, au même endroit de la piste. Vrai s'il y a de quoi comparer.</summary>
        public bool Gap(Vector3 at, out float s)
        {
            s = 0; if (id == "" || best.Count < 5) return false; int c = (int)(t / Every), n = -1; float d = 1e9f; for (int i = Math.Max(0, c - 60); i < Math.Min(best.Count, c + 60); i++) { float q = best[i].p.DistanceSquaredTo(at); if (q < d) { d = q; n = i; } } if (n < 0 || d > 900) return false;
            float part = 0; if (n + 1 < best.Count) { var e = best[n + 1].p - best[n].p; if (e.LengthSquared() > .01f) part = Mathf.Clamp((at - best[n].p).Dot(e) / e.LengthSquared(), -1, 1); } s = t - (n + part) * Every; return true;
        }
        public void Tick(float dt, Vehicle v)
        {
            if (id == "" || v == null) return; if (t >= next && now.Count < Most) { now.Add((v.GlobalPosition, v.GlobalBasis.GetRotationQuaternion())); next += Every; } t += dt; if (body == null || !GodotObject.IsInstanceValid(body)) return; float k = t / Every; int i = (int)k; body.Visible = i + 1 < best.Count && best[i].p.DistanceTo(v.GlobalPosition) > 3; if (i + 1 >= best.Count) return; var (a, qa) = best[i]; var (b, qb) = best[i + 1]; body.GlobalTransform = new Transform3D(new Basis(qa.Slerp(qb, k - i)), a.Lerp(b, k - i));
        }
        /// <summary>Tour bouclé : s'il est meilleur, il devient le fantôme.</summary>
        public void Lap(float time) { if (id == "") return; if (now.Count > 5 && now.Count < Most && (Best <= 0 || time < Best)) { Best = time; best.Clear(); best.AddRange(now); Save(); } now.Clear(); t = next = 0; if (body == null && best.Count > 5) { string c = id; Begin(c, g.Player.Car); } }
        public void Stop() { id = ""; if (body != null && GodotObject.IsInstanceValid(body)) body.QueueFree(); body = null; }
        void Save() { var w = new Packer().U8(1).F32(Best).U16(best.Count); foreach (var (p, q) in best) w.F32(p.X).F32(p.Y).F32(p.Z).Part(q.X, 1).Part(q.Y, 1).Part(q.Z, 1).Part(q.W, 1); using var f = FileAccess.Open(File(id), FileAccess.ModeFlags.Write); f?.StoreBuffer(w.Done()); }
        void Load()
        {
            best.Clear(); Best = 0; if (!FileAccess.FileExists(File(id))) return; var u = new Unpacker(FileAccess.GetFileAsBytes(File(id))); if (u.U8() != 1) return; float time = u.F32(); int n = u.U16(); if (n > Most || !(time > 5)) return; var l = new List<(Vector3, Quaternion)>(); for (int i = 0; i < n; i++) { var p = new Vector3(u.F32(), u.F32(), u.F32()); var q = new Quaternion(u.Part(1), u.Part(1), u.Part(1), u.Part(1)); if (u.Bad || !p.IsFinite() || q.Length() < .5f) return; l.Add((p, q.Normalized())); } best.AddRange(l); Best = time;
        }
        public static void Erase() { foreach (var c in Racing.Courses) if (FileAccess.FileExists(File(c.Id))) DirAccess.RemoveAbsolute(File(c.Id)); }
    }
}
