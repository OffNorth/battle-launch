using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Partie D : la caméra de conduite, ses quatre vues, son retour derrière la voiture et la marche arrière.</summary>
    public sealed partial class AutoTest
    {
        IEnumerator<double> PartCamera()
        {
            NoTraffic(); var st = Straight(RoadClass.Avenue, 90); var at = st.r.At(st.s, st.r.Lane(0)); Go(at); var v = g.Population.Spawn("kestrel", 1, at, U.Yaw(st.r.Dir(st.s))); g.Population.Adopt(v); g.Player.Enter(v); g.Cam.View = 0; g.Cam.Interior = false; g.Cam.Snap(g.Player); yield return 1.5;
            float Away() => g.Cam.GlobalPosition.DistanceTo(v.GlobalPosition);
            float near = Away(); Shot("190_camera");
            g.Input.Cam(); yield return .5; Check("un appui : l'habitacle", g.Cam.Interior);
            g.Input.Cam(); yield return 1.5; Check("deux : la vue de loin", !g.Cam.Interior && g.Cam.View == 1 && Away() > near + 2, $"{near:0.0} puis {Away():0.0} m"); Shot("191_loin");
            g.Input.Cam(); yield return 1.5; var nose = -v.GlobalBasis.Z; Check("trois : au pare-chocs, devant la voiture", g.Cam.View == 2 && (g.Cam.GlobalPosition - v.GlobalPosition).Dot(nose) > v.Spec.Length * .4f, $"{(g.Cam.GlobalPosition - v.GlobalPosition).Dot(nose):0.0} m devant"); Shot("192_parechocs");
            g.Input.Cam(); yield return 1.5; Check("quatre : retour derrière", !g.Cam.Interior && g.Cam.View == 0 && g.Save.CamView == 0 && (g.Cam.GlobalPosition - v.GlobalPosition).Dot(nose) < -2);
            g.Cam.Yaw += 90; g.Input.Gas = true; yield return 1; float held = Mathf.Abs(U.Delta(U.Yaw(v.GlobalBasis), g.Cam.Yaw)); yield return 3; float back = Mathf.Abs(U.Delta(U.Yaw(v.GlobalBasis), g.Cam.Yaw)); g.Input.Gas = false;
            Check("la caméra revient derrière en roulant", back < 20 && v.Forward > 3, $"{held:0}° puis {back:0}°, {v.Forward * 3.6f:0} km/h"); Shot("193_lancee");
        }
    }
}
