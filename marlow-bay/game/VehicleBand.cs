using System.Collections.Generic;
using Godot;

namespace MarlowBay
{
    /// <summary>
    /// Dessin d'une voiture à distance moyenne (au-delà d'une vingtaine de mètres, avant le modèle lointain) : les quatre roues ne font plus qu'un maillage
    /// et l'ombre est celle du modèle simplifié. À cette distance l'image est la même ; il y a deux fois moins d'objets, et beaucoup moins de triangles à projeter.
    /// </summary>
    public sealed partial class Vehicle
    {
        static readonly Dictionary<string, ArrayMesh> fours = new(); static uint pulse; const float NearIn = 18, NearOut = 21;
        MeshInstance3D shade, four; bool mid; uint beat; /// <summary>Pour les essais : la voiture est dans son habit de distance moyenne.</summary>
        public bool Middle => mid;
        /// <summary>Prépare l'habit de distance moyenne, caché tant que la voiture est proche.</summary>
        void Band(ArrayMesh far, ArrayMesh wheel, float close)
        {
            shade = four = null; mid = false; beat = ++pulse; if (far == null || IsAir || IsBoat) return; shade = new MeshInstance3D { Name = "Shade", Mesh = far, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, VisibilityRangeEnd = close, Visible = false }; parts.AddChild(shade);
            if (Bike || wheel == null || Tune != Plain) return; string key = Key(); if (!fours.TryGetValue(key, out var set)) { set = new ArrayMesh(); for (int s = 0; s < wheel.GetSurfaceCount(); s++) { var t = new SurfaceTool(); for (int i = 0; i < 4; i++) t.AppendFrom(wheel, s, new Transform3D(i % 2 == 0 ? Flip : Basis.Identity, WheelPos(i))); t.Commit(set); set.SurfaceSetMaterial(s, wheel.SurfaceGetMaterial(s)); } fours[key] = set; }
            four = new MeshInstance3D { Name = "Four", Mesh = set, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = close, Visible = false }; parts.AddChild(four);
        }
        /// <summary>Change d'habit selon l'éloignement ; un contrôle toutes les huit images suffit.</summary>
        void Dress3()
        {
            if (shade == null || (++beat & 7) != 0) return; bool far = false; if (!PlayerDriven && GetViewport()?.GetCamera3D() is { } eye) { float d = eye.GlobalPosition.DistanceSquaredTo(GlobalPosition); far = d > (mid ? NearIn * NearIn : NearOut * NearOut); } if (far != mid) Swap(far);
        }
        void Swap(bool far)
        {
            mid = far; shade.Visible = far; var cast = far ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On; if (body != null) body.CastShadow = cast; if (cabin is MeshInstance3D top) top.CastShadow = cast; bool one = far && four != null; if (four != null) four.Visible = one;
            foreach (var w in wheels) if (w is MeshInstance3D x) { x.CastShadow = cast; x.Visible = !one; } if (rim != null && rim is MeshInstance3D r) r.CastShadow = cast;
        }
    }
}
