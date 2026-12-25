using UnityEngine;
using Random = UnityEngine.Random;

namespace PetModATT.Client
{
    // How each pet arrives. A pet at the highest level gets the big version.
    internal static class Entrance
    {
        public static float Seconds(int kind) => kind switch { 0 => 1.5f, 1 => 1.8f, 2 => 1.75f, 3 => 2.1f, 4 => 1.6f, _ => 1.9f };

        private static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        // Fills in the act for the time t. Size is how large the pet is compared with normal.
        public static void Play(int kind, Palette tone, float before, float t, Vector3 home, Vector3 facing, float size, float hover, bool grand, ref Act act)
        {
            bool Now(float moment) => before < moment && t >= moment;
            float big = Mathf.Clamp(Mathf.Sqrt(size), .8f, 2.4f);
            act = new Act { At = home, Facing = facing, Pace = 1, Lift = hover };
            if (Now(.001f)) act.Jump = true;
            float land = 9;
            switch (kind)
            {
                case 0: // Drops out of the sky, turning like only cats can, and lands on its feet
                    land = .95f;
                    act.Hidden = t < .25f;
                    if (Now(.001f)) { Sparks.Sound("whoosh1", home + Vector3.up * 3, .8f, .9f); for (int i = 0; i < 2; i++) Sparks.Add(tone.Ring, home + Vector3.up * .03f, Vector3.zero, .9f + .1f * i, (1.5f + .5f * i) * big, .3f, Sparks.Way.Flat); }
                    if (t < land)
                    {
                        float q = Part(t, .25f, land);
                        act.Lift = hover + 6 * (1 - q * q);
                        act.Roll = 540 * (1 - Smooth(q));
                        act.Clip = PetAnimator.Jump;
                        if (!act.Hidden && (int)(t * 40) != (int)(before * 40)) Sparks.Add(tone.Star, home + Vector3.up * (act.Lift + .2f), Vector3.up * .5f, .5f, .18f * big);
                    }
                    else act.Squash = .38f * (1 - Smooth(Part(t, land, land + .28f)));
                    if (Now(land)) { Sparks.Dust(home, 1.2f * big); Sparks.Burst(Palette.GoldStar, home + Vector3.up * .15f, 9, 2.1f, .8f, .09f * big, 5, 1.1f); Sparks.Sound("bounce", home, .7f, .8f); }
                    break;
                case 1: // Blue flames circle, join, and the fox steps out of them
                    land = 1.05f;
                    act.Hidden = t < land;
                    if (Now(.001f)) { Sparks.Add(tone.Ring, home + Vector3.up * .03f, Vector3.zero, 1.5f, .8f * big, 2.4f, Sparks.Way.Flat); Sparks.Sound("fire", home, .8f, .8f); }
                    if (t < 1.05f && (int)(t * 45) != (int)(before * 45))
                    {
                        float a = t * 13, far = (.95f - .75f * Smooth(t)) * big;
                        for (int i = 0; i < 2; i++)
                        {
                            var at = home + new Vector3(Mathf.Cos(a + i * Mathf.PI), 0, Mathf.Sin(a + i * Mathf.PI)) * far + Vector3.up * (.1f + .75f * t * big);
                            Sparks.Add(Palette.Blue, at, Vector3.up * .7f, .5f, .17f * big, .2f, Sparks.Way.Solid, 0, 0, 0, 200, 1.5f);
                            Sparks.Add(tone.Soft, at, Vector3.up * .4f, .4f, .38f * big);
                        }
                    }
                    if (Now(land)) { Sparks.Add(tone.Burst, home + Vector3.up * .4f * big, Vector3.zero, .45f, 1.4f * big, 1.7f, Sparks.Way.Facing, 0, 0, 0, 90); Sparks.Burst(Palette.Blue, home + Vector3.up * .3f, 9, 1.9f, .7f, .17f * big, -1.4f); Sparks.Sound("fire", home, .9f, 1.2f); }
                    act.Lift = hover + .35f * (1 - Smooth(Part(t, land, land + .45f)));
                    act.Squash = -.3f * (1 - Smooth(Part(t, land, land + .35f)));
                    break;
                case 2: // Pops out of a glowing rabbit hole with a somersault
                    land = 1.3f;
                    if (Now(.001f)) { for (int i = 0; i < 3; i++) Sparks.Add(i == 1 ? tone.Swirl : tone.Ring, home + Vector3.up * (.025f + .01f * i), Vector3.zero, 1.35f, .3f * big, 3.1f, Sparks.Way.Flat, 0, 0, 0, 240); Sparks.Sound("bounce", home, .6f, .7f); }
                    act.Hidden = t < .55f;
                    if (Now(.55f)) { Sparks.Dust(home, .8f * big); Sparks.Burst(Palette.Heart, home + Vector3.up * .2f, 8, 2.3f, 1, .11f * big, 4, 1.4f); Sparks.Sound("bounce", home, .9f, 1.15f); }
                    if (t is >= .55f and < 1.3f)
                    {
                        float q = Part(t, .55f, land);
                        act.Lift = hover + 1.7f * 4 * q * (1 - q);
                        act.Pitch = 360 * Smooth(q);
                        act.Clip = PetAnimator.Jump;
                    }
                    else act.Squash = .32f * (1 - Smooth(Part(t, land, land + .25f)));
                    if (Now(land)) Sparks.Dust(home, .7f * big);
                    break;
                case 3: // A wall goes up. The wall comes down. There he is
                {
                    land = 1.15f;
                    var forward = facing.sqrMagnitude > .001f ? facing.normalized : Vector3.forward;
                    var right = new Vector3(forward.z, 0, -forward.x);
                    act.Hidden = t < .7f;
                    for (int i = 0; i < 20; i++)
                        if (Now(.02f + i * .036f))
                        {
                            var at = home + forward * .34f * big + right * ((i % 5 - 2) * .21f * big) + Vector3.up * ((.07f + i / 5 * .125f) * big);
                            Sparks.Add(Palette.Brick, at, Vector3.zero, land - t, .21f * big, .98f, Sparks.Way.Solid);
                            if (i % 5 == 0) Sparks.Sound("hit2", at, .45f, .9f + .05f * i);
                        }
                    if (Now(land))
                    {
                        for (int i = 0; i < 18; i++) Sparks.Add(Palette.Brick, home + forward * .34f * big + right * Random.Range(-.4f, .4f) * big + Vector3.up * Random.Range(.1f, .55f) * big, forward * Random.Range(.8f, 2.8f) + right * Random.Range(-1.6f, 1.6f) + Vector3.up * Random.Range(1f, 3.2f), Random.Range(.9f, 1.4f), .15f * big, .5f, Sparks.Way.Solid, .3f, 8, 0, Random.Range(300, 800), 1, true, home.y);
                        Sparks.Dust(home, 1.7f * big);
                        Sparks.Confetti(home + Vector3.up * .6f, tone);
                        Sparks.Sound("boom", home, .6f, 1.4f);
                    }
                    if (t >= land) { act.Clip = PetAnimator.EmoteB; act.Lift = hover + .22f * Mathf.Sin(Part(t, land, land + .4f) * Mathf.PI); }
                    break;
                }
                case 4: // One bolt of lightning, a crater, and a pose
                    land = .62f;
                    act.Hidden = t < land;
                    if (Now(.001f) || Now(.2f) || Now(.4f)) { Sparks.Add(Palette.Smoke, home + new Vector3(Random.Range(-.3f, .3f), 2.3f * big, Random.Range(-.3f, .3f)), Vector3.zero, .9f, .8f * big, 1.6f); if (t > .1f) Sparks.Add(tone.Soft, home + Vector3.up * 2.2f * big, Vector3.zero, .15f, 1, .5f); }
                    if (Now(land))
                    {
                        for (int i = 0; i < 4; i++) Sparks.Add(Palette.Bolt, home + Vector3.up * (.28f + .55f * i) * big, Vector3.zero, .22f, .62f * big, .9f, Sparks.Way.Solid, 0, 0, 0, 0, 1.2f);
                        Sparks.Boom(tone, home + Vector3.up * .15f, home.y, 1.25f * big);
                        Sparks.Sound("boom", home, .8f, 1.25f);
                    }
                    if (t >= land) { act.Clip = t < 1.35f ? PetAnimator.EmoteB : 0; act.Squash = .3f * (1 - Smooth(Part(t, land, land + .3f))); }
                    break;
                default: // A hole in space opens, and the dragon flies out of it
                {
                    land = 1.25f;
                    var forward = facing.sqrMagnitude > .001f ? facing.normalized : Vector3.forward;
                    var gate = home - forward * 1.1f * big + Vector3.up * (hover + .35f) * Mathf.Max(1, big * .8f);
                    if (Now(.001f)) { Sparks.Add(tone.Swirl, gate, Vector3.zero, 1.6f, .5f * big, 3.6f, Sparks.Way.Facing, 0, 0, 0, 260); Sparks.Add(tone.Ring, gate, Vector3.zero, 1.5f, .5f * big, 3.4f); Sparks.Add(tone.Soft, gate, Vector3.zero, 1.4f, 1.3f * big, 1.4f); Sparks.Sound("hum", gate, .9f, 1.1f); }
                    if (t < 1.2f && (int)(t * 26) != (int)(before * 26)) { var from = Random.onUnitSphere * .9f * big; Sparks.Add(Random.value < .5f ? tone.Star : tone.Spark, gate + from, -from * 2, .4f, .14f * big, .3f); }
                    act.Hidden = t < .55f;
                    float go = Smooth(Part(t, .55f, land));
                    act.At = home - forward * (1.1f * big * (1 - go));
                    act.Lift = hover + .35f * (1 - go) + .35f * Mathf.Sin(go * Mathf.PI);
                    act.Roll = 360 * go;
                    act.Running = 4;
                    act.Squash = -.25f * (1 - go);
                    if (Now(.55f)) { act.Jump = true; Sparks.Add(tone.Burst, gate, Vector3.zero, .4f, 1.3f * big, 1.7f); Sparks.Sound("whoosh1", gate, .9f, 1); }
                    break;
                }
            }
            if (!grand) return;
            if (Now(.02f)) for (int i = 0; i < 3; i++) Sparks.Add(i == 1 ? Palette.Of(0).Ring : tone.Ring, home + Vector3.up * (.03f + .01f * i), Vector3.zero, 1.2f + .3f * i, .5f * big, 5 + i, Sparks.Way.Flat);
            if (!Now(land)) return;
            // The crowning touch: a pillar of light and gold everywhere.
            for (int i = 0; i < 5; i++) Sparks.Add(tone.Soft, home + Vector3.up * (.3f + .5f * i) * big, Vector3.up * .5f, .8f, (.9f - .1f * i) * big, 1.6f);
            Sparks.Burst(Palette.Gold, home + Vector3.up * .3f, 14, 2.9f, 1.1f, .17f * big, 3, 1.6f);
            Sparks.Add(tone.Ring, home + Vector3.up * .05f, Vector3.zero, .8f, .8f * big, 6, Sparks.Way.Flat);
            Sparks.Sound("win", home, .5f, 1.1f);
        }
    }

    // What friendship looks like: a glow from level 3, a brighter trail from 5, sparkles from 7, and everything at once at 10.
    internal sealed class Aura
    {
        private readonly Transform root, halo, ring;
        private readonly Transform[] motes = new Transform[7];
        private readonly Palette tone;
        private int level = -1;
        private float strength;

        public Aura(int kind, Transform body)
        {
            tone = Palette.Of(kind);
            root = new GameObject("Aura").transform;
            root.SetParent(body, false);
            halo = Make("Halo", PetBody.Quad(), tone.Halo.Paint(1));
            ring = Make("Aura ring", PetBody.Tile(), Effects.Glow("circle" + kind, new Color(tone.Main.r, tone.Main.g, tone.Main.b, .55f)));
            for (int i = 0; i < motes.Length; i++) motes[i] = Make("Mote", PetBody.Quad(), (i % 3 == 0 ? Palette.Gold : i % 3 == 1 ? tone.Star : tone.Spark).Paint(1));
            root.gameObject.SetActive(false);
        }

        private Transform Make(string name, Mesh mesh, Material paint)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(root, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            PetBody.Dress(piece.AddComponent<MeshRenderer>(), paint);
            return piece.transform;
        }

        // The colour of a rare pet shines through its glow.
        public void Tint(int color) => halo.GetComponent<MeshRenderer>().sharedMaterial = color == 0 ? tone.Halo.Paint(1) : Effects.Glow("halo", new Color(Rare.Glow[color].r, Rare.Glow[color].g, Rare.Glow[color].b, .42f));

        public void Tick(int now, bool night, bool calm, float middle, float altitude, float dt, Quaternion view)
        {
            // Everyone glows a little at night.
            bool any = now >= 3 || night;
            strength = Mathf.MoveTowards(strength, any && !calm ? 1 : any ? .45f : 0, dt * 1.6f);
            if (strength <= 0)
            {
                if (level >= 0) root.gameObject.SetActive(false);
                level = -1;
                return;
            }
            if (level < 0) root.gameObject.SetActive(true);
            level = now;
            float t = Time.time;
            // Behind the pet as seen from here, so it never covers the face.
            var parent = root.parent;
            float size = Mathf.Max(.01f, parent.lossyScale.x);
            var center = parent.position + Vector3.up * middle * size;
            halo.position = center + view * Vector3.forward * (.22f * size);
            halo.rotation = view;
            float glow = (now >= 10 ? 1.25f : now >= 7 ? 1.1f : now >= 3 ? .95f : .7f) * (night ? 1.2f : 1);
            halo.localScale = Vector3.one * (glow * strength * (1 + .05f * Mathf.Sin(t * 1.9f)));
            ring.localPosition = new Vector3(0, .016f - altitude / size, 0);
            ring.localRotation = Quaternion.Euler(0, t * 24, 0);
            float wide = now >= 10 ? .95f * strength * (1 + .04f * Mathf.Sin(t * 2.4f)) : 0;
            ring.localScale = new Vector3(wide, 1, wide);
            int count = now >= 10 ? 7 : now >= 7 ? 4 : 0;
            for (int i = 0; i < motes.Length; i++)
            {
                if (i >= count)
                {
                    motes[i].localScale = Vector3.zero;
                    continue;
                }
                float life = (t * .32f + i / (float)count) % 1, a = t * (.8f + .1f * i) + i * 2.4f;
                motes[i].localPosition = new Vector3(Mathf.Cos(a) * .32f, .04f + life * .75f, Mathf.Sin(a) * .32f);
                motes[i].rotation = view * Quaternion.Euler(0, 0, t * 60 + i * 40);
                motes[i].localScale = Vector3.one * (.13f * strength * Mathf.Sin(life * Mathf.PI) * (1 + .35f * Mathf.Sin(t * 13 + i * 2)));
            }
        }
    }
}
