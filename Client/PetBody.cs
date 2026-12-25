using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PetModATT.Client
{
    // Turns pet data into one skinned object with one shared material.
    internal sealed class PetBody
    {
        private static Material seed;
        private static bool plainPictures;
        private static readonly Dictionary<PetData, Mesh> Skins = new();
        private static readonly List<Object> Owned = new();

        [StructLayout(LayoutKind.Sequential)]
        private struct RawBoneWeight { public float W0, W1, W2, W3; public int B0, B1, B2, B3; }

        private readonly Transform[] bones;
        private readonly Transform head, body;
        private float yaw, pitch;
        public readonly PetAnimator Animator;

        public PetBody(PetData data, Material coat, Transform parent, float size)
        {
            body = parent;
            Animator = new PetAnimator(data, size);
            bones = new Transform[data.Bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(data.Bones[i]) { layer = 2 }.transform;
                bones[i].SetParent(i == 0 ? parent : bones[data.Parents[i]], false);
            }
            head = bones[Array.IndexOf(data.Bones, "head")];
            bones[0].localScale = Vector3.one * size;
            Apply(true);
            try { Skin(data, coat, parent); }
            catch (Exception error)
            {
                MelonLogger.Warning("Pet Mod ATT | Using jointed pet model: " + error.GetBaseException().Message);
                Jointed(data, coat);
            }
        }

        private static Vector3[] Vectors(float[] values) => MemoryMarshal.Cast<float, Vector3>(values).ToArray();

        public static T Keep<T>(T item) where T : Object
        {
            item.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Owned.Add(item);
            return item;
        }

        public static Mesh BuildMesh(string name, float[] vertices, float[] normals, float[] uv, int[] triangles)
        {
            var mesh = Keep(new Mesh { name = name });
            QuestGame.SetArray(mesh, "vertices", Vectors(vertices));
            QuestGame.SetArray(mesh, "normals", Vectors(normals));
            QuestGame.SetArray(mesh, "uv", MemoryMarshal.Cast<float, Vector2>(uv).ToArray());
            QuestGame.SetArray(mesh, "triangles", triangles);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Skin(PetData data, Material coat, Transform parent)
        {
            // Friends' pets of the same kind share one mesh.
            if (Skins.TryGetValue(data, out var shared) && shared)
            {
                Wear(shared, coat, parent);
                return;
            }
            var mesh = SkinMesh(data);
            Wear(mesh, coat, parent);
            Skins[data] = mesh;
        }

        private static Mesh SkinMesh(PetData data)
        {
            var mesh = BuildMesh("Pet skin", data.Vertices, data.Normals, data.Uv, data.Triangles);
            var raw = new RawBoneWeight[data.VertexCount];
            for (int i = 0; i < raw.Length; i++)
                raw[i] = new RawBoneWeight
                {
                    W0 = data.Weights[i * 4], W1 = data.Weights[i * 4 + 1], W2 = data.Weights[i * 4 + 2], W3 = data.Weights[i * 4 + 3],
                    B0 = data.BoneIndices[i * 4], B1 = data.BoneIndices[i * 4 + 1], B2 = data.BoneIndices[i * 4 + 2], B3 = data.BoneIndices[i * 4 + 3]
                };
            QuestGame.SetArray(mesh, "boneWeights", MemoryMarshal.Cast<RawBoneWeight, BoneWeight>(raw).ToArray());
            QuestGame.SetArray(mesh, "bindposes", MemoryMarshal.Cast<float, Matrix4x4>(data.BindPoses).ToArray());

            return mesh;
        }

        private GameObject Wear(Mesh mesh, Material coat, Transform parent)
        {
            var holder = new GameObject("Pet skin") { layer = 2 };
            holder.transform.SetParent(parent, false);
            try
            {
                var skin = holder.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                QuestGame.SetArray(skin, "bones", bones);
                skin.rootBone = parent;
                skin.localBounds = new Bounds(new Vector3(0, .6f, 0), new Vector3(2.6f, 2.6f, 2.8f));
                Dress(skin, coat);
                return holder;
            }
            catch
            {
                Object.Destroy(holder);
                throw;
            }
        }

        // Backup without skinning: one ordinary mesh on each joint.
        private void Jointed(PetData data, Material coat)
        {
            for (int bone = 0; bone < bones.Length; bone++)
            {
                var map = new Dictionary<int, int>();
                List<float> v = new(), n = new(), uv = new();
                var tris = new List<int>();
                for (int t = 0; t < data.Triangles.Length; t += 3)
                {
                    if (data.BoneIndices[data.Triangles[t] * 4] != bone) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int source = data.Triangles[t + k];
                        if (!map.TryGetValue(source, out int index))
                        {
                            map[source] = index = map.Count;
                            for (int row = 0; row < 3; row++)
                            {
                                float p = data.BindPoses[bone * 16 + 12 + row], d = 0;
                                for (int c = 0; c < 3; c++)
                                {
                                    float m = data.BindPoses[bone * 16 + c * 4 + row];
                                    p += m * data.Vertices[source * 3 + c];
                                    d += m * data.Normals[source * 3 + c];
                                }
                                v.Add(p);
                                n.Add(d);
                            }
                            uv.Add(data.Uv[source * 2]);
                            uv.Add(data.Uv[source * 2 + 1]);
                        }
                        tris.Add(index);
                    }
                }
                if (tris.Count == 0) continue;
                var mesh = BuildMesh("Pet joint", v.ToArray(), n.ToArray(), uv.ToArray(), tris.ToArray());
                bones[bone].gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                Dress(bones[bone].gameObject.AddComponent<MeshRenderer>(), coat);
            }
        }

        public static void Dress(Renderer renderer, Material coat)
        {
            renderer.sharedMaterial = coat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Material Seed()
        {
            if (seed) return seed;
            // Borrow the shader that already displays correctly on the headset.
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.SetActive(false);
            seed = cube.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(cube);
            return seed;
        }

        public static Material Coat(PetPicture picture) => Coat(picture, Color.white);

        public static Material Coat(PetPicture picture, Color tint)
        {
            var material = Keep(new Material(Seed()) { color = tint });
            material.mainTexture = Paint(picture);
            try { material.SetFloat("_Glossiness", .12f); }
            catch (Exception) { /* Cosmetic only. */ }
            return material;
        }

        public static Material Plain(Color color, float glow = 1)
        {
            var material = Keep(new Material(Seed()) { color = color });
            try
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * glow);
            }
            catch (Exception) { /* Cosmetic only. */ }
            return material;
        }

        // See-through pictures use the simplest shader every Unity game contains.
        public static Texture2D Layer(PetPicture picture, bool repeat = false)
        {
            var texture = Paint(picture);
            texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            return texture;
        }

        public static Material Clear(Texture2D picture, Color color)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("The see-through shader is missing.");
            var material = Keep(new Material(shader) { color = color });
            material.mainTexture = picture;
            return material;
        }

        private static Mesh quad;

        // An upright square for glowing sprites.
        public static Mesh Quad() => quad ? quad : quad = BuildMesh("Sprite",
            new float[] { -.5f, -.5f, 0, -.5f, .5f, 0, .5f, .5f, 0, .5f, -.5f, 0 },
            new float[] { 0, 0, -1, 0, 0, -1, 0, 0, -1, 0, 0, -1 }, new float[] { 0, 0, 0, 1, 1, 1, 1, 0 }, new[] { 0, 1, 2, 0, 2, 3 });

        // ---- the galaxy inside: two see-through skins that drift at different speeds
        private Material clouds, stars;
        private static readonly Dictionary<string, Texture2D> Skies = new();

        private static Texture2D Sky(string name)
        {
            if (!Skies.TryGetValue(name, out var sky) || !sky) Skies[name] = sky = Layer(PetPicture.Load(name + ".tex"), true);
            return sky;
        }

        public void AddGalaxy(PetData glow)
        {
            // The strength of each point is stored where other models keep their normals.
            if (!Skins.TryGetValue(glow, out var mesh) || !mesh)
            {
                mesh = SkinMesh(glow);
                var colors = new Color[glow.VertexCount];
                for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1, 1, 1, glow.Normals[i * 3]);
                QuestGame.SetArray(mesh, "colors", colors);
                Skins[glow] = mesh;
            }
            clouds = Clear(Sky("galaxy-clouds"), new Color(1, 1, 1, .9f));
            stars = Clear(Sky("galaxy-stars"), Color.white);
            stars.mainTextureScale = new Vector2(1.7f, 1.7f);
            sky.Add(Wear(mesh, clouds, body));
            sky.Add(Wear(mesh, stars, body));
            stars.renderQueue = clouds.renderQueue + 1;
        }

        private readonly List<GameObject> sky = new();
        public bool HasGalaxy => sky.Count > 0;

        public void ShowGalaxy(bool visible)
        {
            foreach (var layer in sky) layer.SetActive(visible);
        }

        public void MoveGalaxy(float now)
        {
            if (!clouds) return;
            // The clouds swirl slowly. The stars drift the other way and twinkle, which gives depth.
            clouds.mainTextureOffset = new Vector2(now * .035f + .05f * Mathf.Sin(now * .31f), now * .012f + .05f * Mathf.Cos(now * .23f));
            stars.mainTextureOffset = new Vector2(-now * .014f, now * .021f);
            stars.color = new Color(1, 1, 1, .78f + .22f * Mathf.Sin(now * 2.7f) * Mathf.Sin(now * 1.1f));
        }

        private static Texture2D Paint(PetPicture picture)
        {
            if (!plainPictures)
                try
                {
                    var whole = Keep(new Texture2D(picture.Size, picture.Size, TextureFormat.RGBA32, true));
                    QuestGame.CallWithArray(whole, "LoadRawTextureData", picture.Pixels);
                    whole.Apply(false, true);
                    whole.wrapMode = TextureWrapMode.Clamp;
                    whole.filterMode = FilterMode.Trilinear;
                    whole.anisoLevel = 4;
                    return whole;
                }
                catch (Exception error)
                {
                    plainPictures = true;
                    MelonLogger.Warning("Pet Mod ATT | Using smaller pet pictures: " + error.GetBaseException().Message);
                }
            // Backup: draw a smaller version one dot at a time.
            int size = picture.Size, offset = 0;
            while (size > 256)
            {
                offset += size * size * 4;
                size /= 2;
            }
            var texture = Keep(new Texture2D(size, size, TextureFormat.RGBA32, true));
            var p = picture.Pixels;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = offset + (y * size + x) * 4;
                    texture.SetPixel(x, y, new Color(p[i] / 255f, p[i + 1] / 255f, p[i + 2] / 255f, p[i + 3] / 255f));
                }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply();
            return texture;
        }

        // A soft dark spot under the pet, so it stands on the ground instead of floating over it.
        public static Renderer Shadow(Transform parent, float width, float length)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return null;
            const int size = 32;
            var texture = Keep(new Texture2D(size, size, TextureFormat.RGBA32, false));
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1, r = Mathf.Clamp01(1 - (dx * dx + dy * dy));
                    texture.SetPixel(x, y, new Color(0, 0, 0, r * r * .55f));
                }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply();
            var material = Keep(new Material(shader));
            material.mainTexture = texture;
            var spot = new GameObject("Shadow") { layer = 2 };
            spot.transform.SetParent(parent, false);
            spot.transform.localPosition = new Vector3(0, .012f, 0);
            spot.transform.localScale = new Vector3(width, 1, length);
            spot.AddComponent<MeshFilter>().sharedMesh = Tile();
            var renderer = spot.AddComponent<MeshRenderer>();
            Dress(renderer, material);
            return renderer;
        }

        private static Mesh tile, sphere, box;

        // A flat square on the ground.
        public static Mesh Tile() => tile ? tile : tile = BuildMesh("Tile",
            new float[] { -.5f, 0, -.5f, -.5f, 0, .5f, .5f, 0, .5f, .5f, 0, -.5f },
            new float[] { 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 1, 1, 1, 1, 0 }, new[] { 0, 1, 2, 0, 2, 3 });

        public static Mesh Box()
        {
            if (box) return box;
            var v = new List<float>();
            var n = new List<float>();
            var t = new List<int>();
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int start = v.Count / 3;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        var p = new float[3];
                        var d = new float[3];
                        p[axis] = side * .5f;
                        d[axis] = side;
                        p[(axis + 1) % 3] = corner is 0 or 3 ? -.5f : .5f;
                        p[(axis + 2) % 3] = corner < 2 ? -.5f : .5f;
                        v.AddRange(p);
                        n.AddRange(d);
                    }
                    t.AddRange(side > 0 ? new[] { start, start + 1, start + 2, start, start + 2, start + 3 } : new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                }
            return box = BuildMesh("Brick", v.ToArray(), n.ToArray(), new float[v.Count / 3 * 2], t.ToArray());
        }

        public static Mesh Sphere()
        {
            if (sphere) return sphere;
            const int sides = 12, rings = 8;
            var v = new List<float>();
            var uv = new List<float>();
            var t = new List<int>();
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = Mathf.PI * r / rings, b = 2 * Mathf.PI * s / sides;
                    v.Add(Mathf.Sin(a) * Mathf.Cos(b));
                    v.Add(Mathf.Cos(a));
                    v.Add(Mathf.Sin(a) * Mathf.Sin(b));
                    uv.Add(0);
                    uv.Add(0);
                    if (r == rings || s == sides) continue;
                    int i = r * (sides + 1) + s, down = i + sides + 1;
                    t.AddRange(new[] { i, i + 1, down, i + 1, down + 1, down });
                }
            var positions = v.ToArray();
            for (int i = 0; i < positions.Length; i++) positions[i] *= .5f;
            return sphere = BuildMesh("Pet orb", positions, v.ToArray(), uv.ToArray(), t.ToArray());
        }

        // Turns the head towards something interesting, within what a neck can do.
        public void Look(Vector3 at, float amount, float dt)
        {
            var local = body.InverseTransformPoint(at) - body.InverseTransformPoint(head.position);
            float flat = Mathf.Sqrt(local.x * local.x + local.z * local.z);
            bool ahead = local.z > -.4f * flat;
            float wantYaw = ahead ? Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -62, 62) * amount : 0;
            float wantPitch = ahead ? Mathf.Clamp(-Mathf.Atan2(local.y, flat) * Mathf.Rad2Deg, -34, 25) * amount : 0;
            float ease = 1 - Mathf.Exp(-dt * 5);
            yaw += (wantYaw - yaw) * ease;
            pitch += (wantPitch - pitch) * ease;
            if (Mathf.Abs(yaw) + Mathf.Abs(pitch) < .3f) return;
            var facing = body.rotation;
            head.rotation = facing * Quaternion.Euler(pitch, yaw, 0) * Quaternion.Inverse(facing) * head.rotation;
        }

        // Stretches an arm forward, so a held item is easy to see. Works on top of any animation.
        public void Reach(Transform arm, Transform fore, Transform hand, float amount)
        {
            if (amount < .01f) return;
            var facing = body.rotation;
            Aim(arm, fore, facing * new Vector3(.42f, -.18f, 1), amount);
            Aim(fore, hand, facing * new Vector3(-.12f, .55f, 1), amount);
        }

        private static void Aim(Transform joint, Transform next, Vector3 direction, float amount)
        {
            var turn = Quaternion.FromToRotation(next.position - joint.position, direction);
            joint.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * joint.rotation;
        }

        public Transform Bone(string name)
        {
            foreach (var bone in bones)
                if (bone.name == name) return bone;
            return head;
        }

        public void Apply(bool everything = false)
        {
            Animator.Evaluate();
            float[] r = Animator.Rotation, p = Animator.Position, s = Animator.Scale;
            for (int i = everything ? 0 : 1; i < bones.Length; i++)
            {
                Quaternion turn = default;
                turn.x = r[i * 4];
                turn.y = r[i * 4 + 1];
                turn.z = r[i * 4 + 2];
                turn.w = r[i * 4 + 3];
                bones[i].localRotation = turn;
                if (everything || Animator.Moves[i]) bones[i].localPosition = Vector(p, i);
                if (i > 0 && (everything || Animator.Resizes[i])) bones[i].localScale = Vector(s, i);
            }
        }

        private static Vector3 Vector(float[] values, int i)
        {
            Vector3 result = default;
            result.x = values[i * 3];
            result.y = values[i * 3 + 1];
            result.z = values[i * 3 + 2];
            return result;
        }

        // The wheel replaces the root scale, so only the child is sized.
        public static GameObject Icon(string resource, PetData data, Material coat)
        {
            var root = new GameObject(resource);
            root.transform.localScale = Vector3.zero;
            Object.DontDestroyOnLoad(root);
            var shape = new GameObject("Shape") { layer = 2 };
            shape.transform.SetParent(root.transform, false);
            shape.transform.localScale = Vector3.one * .08f;
            shape.AddComponent<MeshFilter>().sharedMesh = BuildMesh(resource, data.Vertices, data.Normals, data.Uv, data.Triangles);
            Dress(shape.AddComponent<MeshRenderer>(), coat);
            return root;
        }

        public static void Release()
        {
            foreach (var item in Owned)
                if (item) Object.Destroy(item);
            Owned.Clear();
            Skins.Clear();
            seed = null;
        }
    }
}
