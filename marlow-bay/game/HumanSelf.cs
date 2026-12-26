using System.Collections.Generic;
using Godot;
using MarlowBay.Core;

namespace MarlowBay
{
    /// <summary>Le personnage du joueur, tel qu'il l'a composé (core/Appearance.cs) : pièces, couleurs, proportions, tatouage et montre.</summary>
    public sealed partial class Human
    {
        People.Frame own; MeshInstance3D watch;
        /// <summary>Squelette de cette personne : celui du modèle, ou le sien si ses proportions ont été réglées.</summary>
        People.Frame Frame => own ?? (woman ? People.Woman : People.Man);
        static readonly float[] Tall = { .92f, .96f, 1, 1.035f, 1.07f }, Wide = { .95f, 1, 1.035f, 1.02f };
        public static Look Portrait(List<int> m)
        {
            int G(Trait t) => Self.Get(m, t); bool f = G(Trait.Sex) == 1; int race = G(Trait.Face), age = G(Trait.Age); int cloth(Trait t) => Self.Cloth[G(t)]; int breed = G(Trait.Breed); string kind = Self.Breeds[breed], mask = Self.MaskParts[G(Trait.Mask)], hat = Self.HatParts[G(Trait.Hat)], hair = Self.HairParts[G(Trait.Hair)]; if (hat is "moto" or "dragon" or "robe_hood" || mask is "mask_cowl" or "mask_gas" or "mask_plague" || G(Trait.Wear) == 17) hair = null; else if (hat != null && hair == "afro01") hair = "short01"; if (hat is "steel" or "net" && hair is "braid01" or "ponytail01") hair = "bob01"; if (hat == "fedora" && hair is "braid01" or "ponytail01") hair = "bob01"; if (Self.Guest(m)) return new Look(true, Self.WearParts[G(Trait.Wear)], null, null, null, null, null, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0); string body = Self.WearParts[G(Trait.Wear)] + (G(Trait.Build) == 3 && G(Trait.Wear) is < 15 ? "_big" : "");
            int beard = f ? 0 : new[] { 0, 4, 9, 15 }[G(Trait.Beard)], print = new[] { 0, 4, 5, 7, 3, 8, 9, 10, 11, 12 }[G(Trait.Print)]; return new Look(f, body, kind ?? new[] { "african", "asian", "caucasian" }[race] + "_" + new[] { "young", "middleage", "old" }[age], hair == null ? null : "hair_" + hair, hat, G(Trait.Glasses) switch { 1 => "glasses", 2 => "shades", _ => null }, G(Trait.Bag) switch { 1 => "bag", 2 => "pack", _ => null }, mask, breed > 1 ? 48 + breed : breed == 1 ? 12 + (f ? 0 : 3) : race * 6 + (f ? 0 : 3) + age, breed > 1 ? Self.Hides[G(Trait.Hide)] : Self.Skins[G(Trait.Skin)], Self.HairTones[G(Trait.HairTone)], cloth(Trait.Top), cloth(Trait.Legs), cloth(Trait.Shoes), cloth(Trait.HatTone), cloth(Trait.BagTone), G(Trait.Eyes), beard + 16 * G(Trait.Tattoo), print);
        }
        public void WearMe(List<int> m)
        {
            m = Self.Clean(m); var l = Portrait(m); int build = Self.Get(m, Trait.Build), side = Self.Get(m, Trait.Shoulders) - 1 + (build == 2 ? 1 : 0), legs = Self.Get(m, Trait.Legroom) - 1; own = side == 0 && legs == 0 ? null : People.Shape(l.Woman, 1 + side * .07f, 1 + legs * .035f); sexed = false; float h = Tall[Self.Get(m, Trait.Height)] * (l.Woman ? .97f : 1); Put(l, 4, 25 + Self.Get(m, Trait.Age) * 22, h); Scale = new Vector3(h * Wide[build], h, h * Wide[build]); Clock(Self.Get(m, Trait.Watch), Self.Get(m, Trait.Wear));
        }
        /// <summary>Pour les essais : le modèle est là ; empreinte de l'allure ; triangles du modèle proche.</summary>
        public bool Dressed => mesh.Mesh is ArrayMesh { } m && m.GetSurfaceCount() > 0; public string Mark => $"{mesh.Mesh?.GetInstanceId()} {Scale} {own?.Local[0]} {own?.Local[People.ArmL]} {tick}"; int tick; public int Triangles => mesh.Mesh is ArrayMesh m ? m.SurfaceGetArrayIndexLen(0) / 3 : 0;
        /// <summary>Montre au poignet gauche, posée sur l'os de l'avant-bras ; par-dessus la manche quand elle est longue.</summary>
        void Clock(int kind, int wear)
        {
            watch?.GetParent().QueueFree(); watch = null; tick = kind; if (kind == 0) return; var d = Frame.Local[People.HandL]; bool sleeve = Self.WearParts[wear] is "sweat" or "jacket" or "suit" or "work" or "shirt" || wear > 12; var on = new BoneAttachment3D(); sk.AddChild(on); on.BoneName = "b" + (People.HandL - 1); var k = new MeshKit { Inner = true, Bevel = 0 }; k.Stand(d * (sleeve ? 1.0f : .93f), d); float r = woman ? .029f : .033f; var strap = kind switch { 1 => new Ink(0xC9CED1, Surf.Steel, .8f, .95f), 2 => new Ink(0xE0B84A, Surf.Steel, .6f, 1), _ => new Ink(0x1B1D20, Surf.Rubber, .9f) }; k.Tube(new Vector3(0, 0, -.009f), new Vector3(0, 0, .009f), r, r, strap, 18, false);
            var face = new Vector3(-1, .25f, 0).Normalized(); k.Tube(face * (r - .004f), face * (r + .009f), .019f, .018f, strap, 20); k.Tube(face * (r + .009f), face * (r + .0095f), .015f, .015f, new Ink(kind == 2 ? 0xF4F0E6 : kind == 3 ? 0x9CFF6A : 0x1B2A3A, Surf.Plain, .2f), 20); watch = k.Spawn("Watch", on, false); watch.VisibilityRangeEnd = 24;
        }
    }
}
