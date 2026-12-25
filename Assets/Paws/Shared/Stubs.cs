using System.Collections.Generic;
using UnityEngine;
using Paws.Core;

namespace Paws.Shared
{
    /// <summary>占位身体。关节位置就是标准位置，动物组的正式身体要保持同样的关节和朝向。</summary>
    public sealed class StubCharacterFactory : ICharacterFactory
    {
        public ICharacterRig Create(string animalId, Transform seatRoot, int seatIndex, AnimalLook look = null) => new StubRig(animalId, seatRoot);
        public System.Threading.Tasks.Task Warm(string animalId, AnimalLook look = null) => System.Threading.Tasks.Task.CompletedTask;
        public void Ahead(System.Collections.Generic.IEnumerable<(string Id, AnimalLook Look)> who) { }
    }

    public sealed class StubRig : ICharacterRig
    {
        readonly ArmRig[] arms = new ArmRig[2]; readonly Dictionary<RigAnchor, Transform> anchors = new Dictionary<RigAnchor, Transform>(); readonly GameObject headShell;
        public string AnimalId { get; } public Transform Root { get; } public Transform Head { get; }
        public ArmRig Arm(HandSide side) => arms[(int)side];
        public Transform Anchor(RigAnchor a) => anchors[a];
        public void SetFirstPerson(bool on) => headShell.SetActive(!on);

        public StubRig(string id, Transform seat)
        {
            AnimalId = id; var a = AnimalCatalog.Find(id); Root = Prim.Node("Rig_" + id, seat);
            Material fur = PawsMat.Lit(a.Fur), paw = PawsMat.Lit(a.Paw), cloth = PawsMat.Lit(a.Cloth), light = PawsMat.Lit(a.FurLight);
            Prim.Make(PrimitiveType.Capsule, "Torso", Root, new Vector3(0, .74f, 0), new Vector3(.36f, .36f, .28f), cloth);
            Head = Prim.Node("Head", Root, SeatMetrics.HeadCenter); headShell = Prim.Node("Shell", Head).gameObject;
            Prim.Make(PrimitiveType.Sphere, "Skull", headShell.transform, Vector3.zero, Vector3.one * .30f, fur);
            Prim.Make(PrimitiveType.Sphere, "Muzzle", headShell.transform, new Vector3(0, -.05f, .15f), new Vector3(.13f, .10f, .16f), light);
            for (int s = -1; s <= 1; s += 2)
            {
                Prim.Make(PrimitiveType.Sphere, "Ear", headShell.transform, new Vector3(.10f * s, .15f, 0), Vector3.one * .09f, fur);
                Prim.Make(PrimitiveType.Sphere, "Eye", headShell.transform, new Vector3(.06f * s, .03f, .135f), Vector3.one * .03f, PawsMat.Lit("#16121A", .6f));
            }
            void Put(RigAnchor k, Transform p, Vector3 seatPos) { var t = Prim.Node(k.ToString(), p); t.position = Root.TransformPoint(seatPos); t.rotation = Root.rotation; anchors[k] = t; }
            Put(RigAnchor.Eye, Head, SeatMetrics.Eye); Put(RigAnchor.Mouth, Head, SeatMetrics.Mouth); Put(RigAnchor.Chin, Head, SeatMetrics.Chin);
            Put(RigAnchor.NapeRight, Head, SeatMetrics.Nape); Put(RigAnchor.NapeLeft, Head, SeatMetrics.For(SeatMetrics.Nape, HandSide.Left));
            Put(RigAnchor.ChestPocket, Root, SeatMetrics.ChestPocket); Put(RigAnchor.Fan, Root, SeatMetrics.Fan); Put(RigAnchor.Badge, Root, new Vector3(.10f, .94f, .15f)); Put(RigAnchor.Halo, Head, new Vector3(0, 1.42f, .01f));
            arms[0] = BuildArm(HandSide.Left, cloth, fur, paw); arms[1] = BuildArm(HandSide.Right, cloth, fur, paw);
        }

        ArmRig BuildArm(HandSide side, Material sleeve, Material fur, Material paw)
        {
            var r = new ArmRig(); float s = side == HandSide.Right ? 1 : -1;
            r.Shoulder = Prim.Node("Shoulder_" + side, Root, SeatMetrics.For(SeatMetrics.Shoulder, side), Quaternion.Euler(60, 0, 0));
            Prim.Limb("Upper", r.Shoulder, Vector3.zero, Vector3.forward * r.UpperLength, .055f, sleeve);
            r.Elbow = Prim.Node("Elbow", r.Shoulder, Vector3.forward * r.UpperLength, Quaternion.Euler(-70, 0, 0));
            Prim.Limb("Fore", r.Elbow, Vector3.zero, Vector3.forward * r.ForeLength, .045f, fur);
            r.Wrist = Prim.Node("Wrist", r.Elbow, Vector3.forward * r.ForeLength);
            r.Palm = Prim.Node("Palm", r.Wrist, new Vector3(0, 0, .045f));
            Prim.Make(PrimitiveType.Sphere, "PalmMesh", r.Palm, Vector3.zero, new Vector3(.10f, .05f, .10f), paw);
            r.Fingers = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * .026f; r.Fingers[i] = Prim.Node("Finger" + i, r.Palm, new Vector3(x, 0, .035f));
                Prim.Limb("Mesh", r.Fingers[i], Vector3.zero, Vector3.forward * .04f, .014f, paw);
            }
            r.CardGrip = Prim.Node("CardGrip", r.Palm, new Vector3(0, -.03f, .07f), Quaternion.Euler(90, 0, 0));
            r.CigaretteGrip = Prim.Node("CigaretteGrip", r.Palm, new Vector3(.012f * s, .005f, .085f), Quaternion.Euler(0, 90 * -s, 0));
            return r;
        }
    }

    public sealed class StubTable : ITableView
    {
        readonly List<Transform> seats = new List<Transform>();
        public Transform Root { get; private set; } public Transform PlayPile { get; private set; } public int SeatCount => seats.Count;
        public Transform SeatRoot(int i) => seats[i];
        public void SetNamePlate(int seat, string text) { }
        public void SetTurn(int seat) { }
        public static ITableView Create(Transform parent, int count, string place = "")
        {
            var t = new StubTable { Root = Prim.Node("StubTable", parent) };
            Prim.Make(PrimitiveType.Cylinder, "Top", t.Root, new Vector3(0, SeatMetrics.TableTop - SeatMetrics.TableThickness / 2, 0), new Vector3(SeatMetrics.TableRadius * 2, SeatMetrics.TableThickness / 2, SeatMetrics.TableRadius * 2), PawsMat.Lit("#8A5530"));
            Prim.Make(PrimitiveType.Plane, "Floor", t.Root, Vector3.zero, Vector3.one, PawsMat.Lit("#3B3440"));
            t.PlayPile = Prim.Node("PlayPile", t.Root, new Vector3(0, SeatMetrics.TableTop + .002f, 0));
            var l = Prim.Node("Lamp", t.Root, new Vector3(0, 2.1f, 0)).gameObject.AddComponent<Light>(); l.type = LightType.Point; l.range = 6; l.intensity = 6; l.color = new Color(1f, .85f, .62f); l.shadows = LightShadows.Soft;
            t.SetSeatCount(count); return t;
        }
        public void SetSeatCount(int count)
        {
            foreach (var s in seats) if (Application.isPlaying) Object.Destroy(s.gameObject); else Object.DestroyImmediate(s.gameObject);
            seats.Clear();
            for (int i = 0; i < count; i++) { var p = SeatMetrics.Seat(i, count); seats.Add(Prim.Node("Seat" + i, Root, p.position, p.rotation)); }
        }
    }
}
