using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    public sealed partial class Vehicle
    {
        static (ArrayMesh, ArrayMesh, ArrayMesh) Shapes(VehicleSpec s, int paint)
        {
            const int Glass = 0x1B2A33, Dark = 0x1A1D20, Head = 0xFFF1CF, Tail = 0xE02A1E; float L = s.Length, W = s.Width, H = s.Height, R = s.WheelRadius; var k = new MeshKit(); var c = new MeshKit(); bool hasCabin = true;
            void Lights(float y, float z0, float z1, float w) { foreach (int q in new[] { -1, 1 }) { k.Box(new Vector3(q * w, y, z0), new Vector3(W * .2f, .12f, .06f), Head, true); k.Box(new Vector3(q * w, y + .04f, -z1), new Vector3(W * .24f, .1f, .06f), Tail, true); } }
            void Arches() { foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) k.Tube(new Vector3(a * (W * .5f - .2f), R, b * L * .31f), new Vector3(a * (W * .5f + .012f), R, b * L * .31f), R * 1.16f, R * 1.16f, Dark, 14); }
            switch (s.Class)
            {
                case VehicleClass.Motorcycle:
                    hasCabin = false; k.Loft(new Vector3(0, .62f, .12f), new Vector2(.24f, .7f), new Vector2(.2f, .45f), .3f, new Vector2(0, -.05f), paint); k.Loft(new Vector3(0, .74f, -.5f), new Vector2(.22f, .75f), new Vector2(.16f, .5f), .13f, new Vector2(0, -.08f), Dark); k.Box(new Vector3(0, .45f, 0), new Vector3(.3f, .34f, .5f), 0x6A7178);
                    foreach (int q in new[] { -1, 1 }) { k.Tube(new Vector3(q * .1f, .95f, .5f), new Vector3(q * .1f, R, L * .36f), .03f, .03f, 0xAEB4B8, 6); k.Tube(new Vector3(q * .1f, .5f, -.2f), new Vector3(q * .1f, R, -L * .36f), .03f, .03f, 0xAEB4B8, 6); k.Tube(new Vector3(0, 1.0f, .45f), new Vector3(q * .36f, 1.06f, .3f), .025f, .025f, Dark, 6); }
                    k.Tube(new Vector3(.2f, .35f, 0), new Vector3(.22f, .5f, -.8f), .05f, .07f, 0xAEB4B8, 8); k.Loft(new Vector3(0, .84f, .56f), new Vector2(.3f, .2f), new Vector2(.2f, .06f), .3f, new Vector2(0, -.1f), paint); k.Box(new Vector3(0, .92f, .67f), new Vector3(.18f, .1f, .04f), Head, true); k.Box(new Vector3(0, .84f, -.92f), new Vector3(.14f, .06f, .04f), Tail, true); break;
                case VehicleClass.Boat:
                    hasCabin = false; k.Loft(new Vector3(0, -.55f, -.3f), new Vector2(W * .55f, L * .7f), new Vector2(W, L * .82f), 1.05f, new Vector2(0, -.1f), 0xF1ECE0); k.Loft(new Vector3(0, .05f, L * .3f), new Vector2(W * .8f, L * .3f), new Vector2(W * .55f, L * .4f), .5f, new Vector2(0, .2f), paint);
                    k.Box(new Vector3(0, .52f, -.4f), new Vector3(W + .06f, .1f, L * .82f), paint); k.Box(new Vector3(0, .8f, .55f), new Vector3(W * .7f, .6f, .5f), 0xF1ECE0); k.Loft(new Vector3(0, 1.1f, .65f), new Vector2(W * .7f, .08f), new Vector2(W * .55f, .05f), .45f, new Vector2(0, -.25f), Glass); k.Box(new Vector3(0, .72f, -.65f), new Vector3(1.3f, .35f, .6f), 0x9A7B55); k.Box(new Vector3(0, .6f, -L * .46f), new Vector3(.5f, .9f, .4f), Dark); break;
                case VehicleClass.Truck:
                    k.Box(new Vector3(0, R + .15f, 0), new Vector3(W * .8f, .3f, L * .96f), Dark); k.Loft(new Vector3(0, R, L * .37f), new Vector2(W, L * .25f), new Vector2(W * .96f, L * .22f), 1.2f, Vector2.Zero, paint); k.Box(new Vector3(0, R + .3f + (H - R) * .45f, -L * .14f), new Vector3(W, (H - R) * .85f, L * .68f), 0xE8E6DF); k.Box(new Vector3(0, H * .55f, -L * .14f), new Vector3(W + .02f, .35f, L * .68f), paint);
                    c.Loft(new Vector3(0, R + 1.2f, L * .37f), new Vector2(W * .96f, L * .22f), new Vector2(W * .84f, L * .15f), .85f, new Vector2(0, -.12f), Glass); c.Box(new Vector3(0, R + 2.07f, L * .355f), new Vector3(W * .86f, .08f, L * .16f), paint); Lights(R + .3f, L * .497f, L * .48f, W * .36f); Arches(); break;
                default:
                    bool low = s.Class == VehicleClass.Super || s.Class == VehicleClass.Sports, suv = s.Class == VehicleClass.Suv; float belt = H * (low ? .6f : .57f), floor = R * .62f; int col = s.Class == VehicleClass.Police ? 0xF1F1EC : paint;
                    k.Loft(new Vector3(0, floor, 0), new Vector2(W * .95f, L * .96f), new Vector2(W, L), (belt - floor) * .55f, Vector2.Zero, col); k.Loft(new Vector3(0, floor + (belt - floor) * .55f, 0), new Vector2(W, L), new Vector2(W * .88f, L * (low ? .8f : .92f)), (belt - floor) * .45f, new Vector2(0, low ? -L * .05f : 0), col);
                    k.Box(new Vector3(0, floor + .06f, 0), new Vector3(W * 1.01f, .12f, L * .55f), Dark); k.Box(new Vector3(0, floor + .14f, L * .49f), new Vector3(W * .6f, .16f, .06f), Dark); foreach (int q in new[] { -1, 1 }) k.Box(new Vector3(q * (W * .5f + .06f), belt + .06f, L * .13f), new Vector3(.16f, .11f, .1f), col);
                    if (s.Class == VehicleClass.Super) { k.Box(new Vector3(0, belt + .2f, -L * .45f), new Vector3(W * .92f, .035f, .3f), Dark); foreach (int q in new[] { -1, 1 }) k.Box(new Vector3(q * W * .32f, belt + .08f, -L * .45f), new Vector3(.04f, .24f, .18f), Dark); }
                    if (s.Class == VehicleClass.Police) k.Box(new Vector3(0, (floor + belt) * .52f, 0), new Vector3(W * 1.015f, .22f, L * .8f), 0x24476B);
                    float ch = H - belt - .05f, cl = L * (suv ? .66f : low ? .46f : .52f), cz = suv ? -L * .1f : -L * .06f; c.Loft(new Vector3(0, belt - .01f, cz), new Vector2(W * .87f, cl), new Vector2(W * .7f, cl * (suv ? .8f : .52f)), ch, new Vector2(0, suv ? -.08f : -.1f), Glass); c.Box(new Vector3(0, H - .035f, cz + (suv ? -.08f : -.1f)), new Vector3(W * .72f, .06f, cl * (suv ? .82f : .55f)), col);
                    if (s.Class == VehicleClass.Police) { c.Box(new Vector3(-.3f, H + .05f, cz - .1f), new Vector3(.5f, .11f, .24f), 0xFF3524, true); c.Box(new Vector3(.3f, H + .05f, cz - .1f), new Vector3(.5f, .11f, .24f), 0x2F6BFF, true); } Lights(floor + (belt - floor) * .55f, L * .488f, L * .49f, W * .34f); Arches(); break;
            }
            var w = new MeshKit(); float t = s.Class == VehicleClass.Motorcycle ? .08f : .12f + R * .1f; w.Tube(new Vector3(-t, 0, 0), new Vector3(t, 0, 0), R, R, 0x17181A, 14); w.Tube(new Vector3(-t - .006f, 0, 0), new Vector3(t + .006f, 0, 0), R * .62f, R * .62f, 0xAEB4B8, 10); for (int i = 0; i < 3; i++) { w.M = new Basis(Vector3.Right, Mathf.DegToRad(i * 60)); w.Box(Vector3.Zero, new Vector3(t * 2 + .03f, R * 1.15f, R * .16f), 0x6A7178); }
            return (k.Build(), hasCabin ? c.Build() : null, w.Build());
        }
    }
}
