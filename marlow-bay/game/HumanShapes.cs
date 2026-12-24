using Godot;

namespace MarlowBay
{
    public sealed partial class Human
    {
        static ArrayMesh Make(int skin, int hair, int top, int legs, int shoes, int hat, int style, Extra e)
        {
            var k = new MeshKit(); bool bare = (e & (Extra.Skirt | Extra.Shorts)) != 0;
            k.Bone = 0; k.Loft(new Vector3(0, .86f, 0), new Vector2(.33f, .22f), new Vector2(.32f, .2f), .2f, Vector2.Zero, legs);
            k.Bone = 1; k.Loft(new Vector3(0, 1.04f, 0), new Vector2(.32f, .2f), new Vector2(.43f, .25f), .36f, Vector2.Zero, top); k.Loft(new Vector3(0, 1.4f, 0), new Vector2(.43f, .25f), new Vector2(.18f, .16f), .09f, Vector2.Zero, top);
            k.Bone = 2; k.Tube(new Vector3(0, 1.46f, 0), new Vector3(0, 1.56f, 0), .06f, .055f, skin, 6, false); k.Ball(new Vector3(0, 1.66f, .01f), new Vector3(.105f, .135f, .12f), skin, 10);
            k.Box(new Vector3(0, 1.645f, .13f), new Vector3(.03f, .045f, .035f), skin); foreach (int s in new[] { -1, 1 }) { k.Box(new Vector3(s * .042f, 1.685f, .117f), new Vector3(.026f, .016f, .012f), 0x1A1A1C); k.Box(new Vector3(s * .042f, 1.712f, .115f), new Vector3(.04f, .009f, .015f), hair); }
            k.Ball(new Vector3(0, 1.71f, -.022f), new Vector3(.114f, .115f, .118f), hair, 8); if (style == 2) k.Ball(new Vector3(0, 1.56f, -.07f), new Vector3(.1f, .16f, .06f), hair, 8);
            if (hat >= 0) { k.Tube(new Vector3(0, 1.74f, 0), new Vector3(0, 1.83f, 0), .125f, .105f, hat, 10); k.Box(new Vector3(0, 1.745f, .14f), new Vector3(.17f, .015f, .11f), hat); }
            if ((e & Extra.Beard) != 0) k.Ball(new Vector3(0, 1.6f, .05f), new Vector3(.085f, .07f, .085f), hair, 8); if ((e & Extra.Bun) != 0) k.Ball(new Vector3(0, 1.8f, -.08f), Vector3.One * .06f, hair, 6);
            if ((e & Extra.Glasses) != 0) { foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(s * .045f, 1.685f, .13f), new Vector3(.062f, .038f, .008f), 0x15171A); k.Box(new Vector3(0, 1.69f, .132f), new Vector3(.03f, .008f, .006f), 0x15171A); }
            k.Bone = 1; if ((e & Extra.Pack) != 0) { k.Loft(new Vector3(0, 1.1f, -.19f), new Vector2(.3f, .16f), new Vector2(.26f, .12f), .34f, Vector2.Zero, 0x7A3B2E); k.Box(new Vector3(0, 1.2f, -.275f), new Vector3(.2f, .14f, .03f), 0x5A2A20); }
            if ((e & Extra.Vest) != 0) { k.Loft(new Vector3(0, 1.05f, 0), new Vector2(.37f, .25f), new Vector2(.46f, .29f), .33f, Vector2.Zero, 0xE8842A); k.Box(new Vector3(0, 1.2f, 0), new Vector3(.43f, .045f, .285f), 0xF4F0C0); }
            if ((e & Extra.Apron) != 0) k.Box(new Vector3(0, 1.1f, .125f), new Vector3(.27f, .42f, .02f), 0x33475B); if ((e & Extra.Tie) != 0) k.Loft(new Vector3(0, 1.12f, .125f), new Vector2(.055f, .015f), new Vector2(.035f, .015f), .3f, Vector2.Zero, top % 2 == 0 ? 0xB8433A : 0x24476B);
            if ((e & Extra.Coat) != 0) { k.Bone = 0; k.Loft(new Vector3(0, .62f, -.02f), new Vector2(.42f, .3f), new Vector2(.36f, .25f), .42f, Vector2.Zero, top); }
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1 : 1; k.Bone = 3 + side * 2; k.Ball(new Vector3(s * .215f, 1.43f, 0), Vector3.One * .078f, top, 6); k.Tube(new Vector3(s * .215f, 1.44f, 0), new Vector3(s * .23f, 1.16f, 0), .066f, .052f, style == 2 ? skin : top, 7);
                k.Bone++; k.Tube(new Vector3(s * .23f, 1.17f, 0), new Vector3(s * .235f, .92f, .01f), .048f, .036f, style == 1 ? top : skin, 7); k.Ball(new Vector3(s * .235f, .875f, .015f), new Vector3(.032f, .06f, .045f), skin, 6);
                k.Bone = 7 + side * 2; k.Tube(new Vector3(s * .095f, .93f, 0), new Vector3(s * .1f, .5f, 0), .092f, .066f, (e & Extra.Skirt) != 0 ? skin : legs, 8); if ((e & Extra.Skirt) != 0) k.Tube(new Vector3(s * .06f, .95f, 0), new Vector3(s * .1f, .56f, 0), .13f, .17f, legs, 8); k.Bone++; k.Tube(new Vector3(s * .1f, .51f, 0), new Vector3(s * .1f, .09f, -.01f), .064f, .048f, bare ? skin : legs, 8); k.Box(new Vector3(s * .1f, .045f, .045f), new Vector3(.095f, .09f, .27f), shoes);
            }
            return k.Build();
        }
    }
}
