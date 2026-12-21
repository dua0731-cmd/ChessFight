using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    // Optional play-mode smoke test. Runs only in the lobby capture fixture (-courtChecks).
    // All player writes are scoped to unique temporary owners. The fixture's book is restored afterwards.
    public static class CourtChecks
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static string report;
        static void Expect(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Court check failed: " + label);
            File.AppendAllText(report, "PASS " + label + Environment.NewLine);
        }

        public static void Run(NetworkHudView hud, Camera view, string folder)
        {
            if (!Application.isPlaying || !MatchRecords.Previewing) throw new InvalidOperationException("Requires capture fixture.");
            report = Path.Combine(folder, "court-checks.txt");
            File.WriteAllText(report, "");
            var owner = MatchRecords.Owner;
            var preview = MatchRecords.Book;
            string key = "ui17-check-" + Guid.NewGuid().ToString("N");
            try
            {
                var at = view.transform.position;
                var turn = view.transform.rotation;
                var angle = view.fieldOfView;
                var actions = (Dictionary<Button, Action>)typeof(NetworkHudView).GetField("actions", Hidden).GetValue(hud);
                void Press(string id)
                {
                    Action action = null;
                    foreach (var pair in actions)
                        if (pair.Key.name == id && pair.Key.parent != null && pair.Key.enabledSelf)
                        { action = pair.Value; break; }
                    if (action == null) throw new InvalidOperationException("Unavailable button " + id);
                    action();
                }
                MatchRecords.Owner = key;
                Expect(CourtCloset.Balance == 3 && !CourtCloset.Owned(2), "fresh temporary account");
                hud.SetTab(LobbyTab.Shop);
                hud.PreviewShop(2, false);
                Press("lb-shop-primary");
                Expect(CourtCloset.Balance == 3 && !CourtCloset.Owned(2), "selection alone does not charge");
                Press("lb-shop-cancel");
                Expect(CourtCloset.Balance == 3 && !CourtCloset.Owned(2), "purchase cancel");
                Press("lb-shop-primary");
                hud.SetTab(LobbyTab.Play);
                hud.SetTab(LobbyTab.Shop);
                Press("lb-shop-primary");
                Expect(CourtCloset.Balance == 3, "leaving the shop invalidates a purchase confirmation");
                Press("lb-shop-primary");
                Expect(CourtCloset.Balance == 0 && CourtCloset.Owned(2), "purchase once");
                Press("lb-shop-primary");
                Expect(CourtCloset.Worn(2), "equip purchased rapier");
                Press("lb-shop-item-4");
                Press("lb-shop-primary");
                Expect(CourtCloset.Worn(4) && CourtCloset.Worn(2), "two slots independent");
                Press("lb-shop-item-1");
                Press("lb-shop-primary");
                Expect(hud.Tab == LobbyTab.Goals, "locked prize opens goals");
                MatchRecords.Owner = key + "-other";
                Expect(!CourtCloset.Owned(2) && CourtCloset.Balance == 3 && !CourtCloset.Worn(4), "different account");
                MatchRecords.Owner = key;
                Expect(CourtCloset.Owned(2) && CourtCloset.Balance == 0 && CourtCloset.Worn(4) && CourtCloset.Worn(2), "saved selection and wallet after account reload");
                MatchRecords.Arm(7001, GameModes.KingRush.Key);
                CourtCloset.Refresh();
                Expect(CourtCloset.Balance == 0 && !CourtCloset.TryTakeReceipt(out _), "held match pays nothing");
                MatchRecords.Finish(new MatchRecord { Mode = GameModes.KingRush.Key, Result = RecordResult.Loss });
                Expect(CourtCloset.Balance == 1 && CourtCloset.Owned(10) && CourtCloset.TryTakeReceipt(out var msg) &&
                    msg.Contains(CourtCloset.Name(10)) && !CourtCloset.TryTakeReceipt(out _), "first finish pays once and queues one reward notice");
                MatchRecords.Finish(new MatchRecord { Mode = GameModes.KingRush.Key, Result = RecordResult.Win });
                Expect(CourtCloset.Balance == 1 && !CourtCloset.TryTakeReceipt(out _), "repeat finish is not a second award");
                MatchRecords.Arm(7002, GameModes.SwordFight.Key, false, true, 1);
                MatchRecords.Finish(new MatchRecord { Mode = GameModes.SwordFight.Key, Result = RecordResult.Win, Knockouts = 3 });
                Expect(CourtCloset.Balance == 2 && CourtCloset.Owned(3) && CourtCloset.TryTakeReceipt(out var prize) &&
                    prize.Contains(CourtCloset.Name(3)), "custom sword match unlocks crescent and issues a receipt");
                MatchRecords.Owner = key + "-other";
                MatchRecords.Owner = key;
                Expect(CourtCloset.Owned(3) && CourtCloset.Worn(4) && CourtCloset.Balance == 2 && !CourtCloset.TryTakeReceipt(out _),
                    "award and purchase survive reload without repeated notices");
                for (ulong i = 7003; i <= 7005; i++)
                {
                    MatchRecords.Arm(i, GameModes.KingRush.Key);
                    MatchRecords.Finish(new MatchRecord { Mode = GameModes.KingRush.Key, Result = RecordResult.Loss });
                }
                Expect(CourtCloset.TryTakeReceipt(out var unlocked) && unlocked.Contains(CourtCloset.Name(1))
                    && !unlocked.Contains(CourtCloset.Name(33)), "high item IDs never alias the five-game prize");
                MatchRecords.Preview(new RecordBook());
                for (int i = 0; i < 5; i++)
                    MatchRecords.Book.Add(new MatchRecord { Mode = GameModes.KingRush.Key, Result = RecordResult.Loss, Match = (ulong)(i + 1) });
                CourtCloset.Refresh();
                Expect(CourtCloset.Owned(1) && CourtCloset.Owned(10) && CourtCloset.Balance == 8, "prizes granted on five completed losses");
                hud.SetTab(LobbyTab.Shop);
                hud.PreviewShop(1, false);
                Press("lb-shop-primary");
                Press("lb-shop-item-10");
                Press("lb-shop-primary");
                Expect(CourtCloset.Worn(10) && CourtCloset.Worn(1), "equip earned spray and sword");
                Press("lb-shop-kind-3");
                for (int k = 1; k <= 4; k++)
                    Expect(EmoteKeys.Resolve(k) == 0 && CourtCloset.NativeKey(PieceKind.Rook, k) == 0, "empty control " + k);
                Press("lb-shop-item-11");
                Press("lb-shop-primary");
                Press("lb-shop-primary");
                Expect(CourtCloset.Balance == 7 && CourtCloset.Owned(11) && !CourtCloset.Owned(12) && !CourtCloset.Worn(11),
                    "single native taunt only, not automatically bound");
                Press("lb-perform-1");
                Press("lb-shop-primary");
                Expect(EmoteKeys.Resolve(2) == 2 && EmoteKeys.Resolve(5) == 0 && CourtCloset.NativeKey(PieceKind.Rook, 2) == 0,
                    "Ctrl+2 plays only purchased pawn taunt");
                Press("lb-perform-3");
                Press("lb-shop-primary");
                Expect(EmoteKeys.Resolve(4) == 2 && EmoteKeys.Resolve(2) == 0, "move without duplicate binding");
                Press("lb-shop-primary");
                Expect(EmoteKeys.Resolve(4) == 0, "unbind key");
                hud.TestCollection();
                for (int id = 0; id < CourtCloset.Count; id++)
                    if (!CourtCloset.Owned(id)) throw new InvalidOperationException("Missing trial item " + id);
                Expect(CourtCloset.Assign(34, 3) && CourtCloset.NativeKey(PieceKind.Queen, 3) == 5, "last native emote and last catalog page");
                hud.TestCollection();
                Expect(!CourtCloset.Owned(34) && CourtCloset.NativeKey(PieceKind.Queen, 3) == 0 && CourtCloset.Balance == 7,
                    "trial exit restores actual collection");
                Press("lb-shop-next");
                Press("lb-shop-next");
                Press("lb-shop-item-34");
                hud.SetTab(LobbyTab.Record);
                hud.SetTab(LobbyTab.Codex);
                hud.SetTab(LobbyTab.Play);
                Expect((at - view.transform.position).sqrMagnitude < .00001f && Quaternion.Angle(turn, view.transform.rotation) < .001f
                    && Mathf.Abs(angle - view.fieldOfView) < .001f, "tab actions preserve lobby camera");
                for (int id = 0; id < CourtCloset.Count; id++)
                {
                    var tex = LobbyArt.Court(CourtCloset.Picture(id));
                    if (tex == null || tex.width < 32) throw new InvalidOperationException("Missing item " + id);
                }
                Expect(true, "35 item images");
                CheckPerformances(folder);
                CheckActor();
                CheckProps(folder);
            }
            finally
            {
                MatchRecords.Owner = owner;
                MatchRecords.Preview(preview);
                foreach (var id in new[] { key, key + "-other" })
                {
                    PlayerPrefs.DeleteKey("ChessFight.Closet.v1." + id);
                    foreach (var suffix in new[] { "", ".pending", ".seal" })
                        PlayerPrefs.DeleteKey("ChessFight.Records." + id + suffix);
                }
                PlayerPrefs.Save();
                hud.SetTab(LobbyTab.Play);
                hud.PreviewShop(1, false);
            }
        }

        static void CheckPerformances(string folder)
        {
            var old = RenderTexture.active;
            var image = new Texture2D(576, 576, TextureFormat.RGBA32, false);
            try
            {
                for (int id = 0; id < CourtCloset.Count; ++id)
                {
                    if (CourtInventory.Kind(id) != CourtInventory.Emote) continue;
                    int index = CourtInventory.Native(id) - 1;
                    using (var actor = new CourtPerformance(CourtInventory.Performer(id), index))
                    {
                        if (!actor.Texture) throw new InvalidOperationException("Load performance " + id);
                        actor.SampleIcon(index == 3 ? .66f : .34f);
                        RenderTexture.active = actor.Texture;
                        image.ReadPixels(new Rect(0, 0, 576, 576), 0, 0);
                        image.Apply();
                        RenderTexture.active = old;
                        File.WriteAllBytes(Path.Combine(folder, "performance" + id + ".png"), image.EncodeToPNG());
                    }
                }
                Expect(true, "all 25 original animation and effect players");
            }
            finally { RenderTexture.active = old; Object.Destroy(image); }
        }

        static void CheckActor()
        {
            var shader = Resources.Load<Shader>("CourtUI/Stamp");
            Expect(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "stamp shader");
            var origin = new Vector3(1000f, 100f, 1000f);
            var floor = new GameObject("Court checks surface");
            floor.transform.position = origin - Vector3.up * .5f;
            floor.AddComponent<BoxCollider>().size = new Vector3(7f, 1f, 7f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RagdollPawn.prefab");
            var actor = Object.Instantiate(prefab, origin, Quaternion.identity);
            try
            {
                var pawn = actor.GetComponent<RagdollPawn>();
                var appearance = CourtAppearance.Bind(pawn, true, 1);
                Physics.SyncTransforms();
                Expect(!appearance.TryShow(7) && !appearance.TryShow(3), "reject unequipped or non-gesture");
                Expect(appearance.TryShow(10) && GameObject.Find("Court spray") != null && !appearance.TryShow(10)
                    && CourtSignals.SprayOf(CourtSignals.Local) == 10, "equipped spray on physics floor, cooldown and signal");
                var decal = GameObject.Find("Court spray").transform;
                var at = decal.position;
                floor.transform.position += Vector3.right;
                typeof(CourtAppearance).GetMethod("LateUpdate", Hidden).Invoke(appearance, null);
                Expect((decal.position - at - Vector3.right).sqrMagnitude < .0001f, "paint follows the supporting platform");
                var other = Object.Instantiate(prefab, origin + Vector3.left, Quaternion.identity);
                try
                {
                    var remote = CourtAppearance.Bind(other.GetComponent<RagdollPawn>(), false, 2);
                    int count = CountMarks("Court spray");
                    remote.Receive(CourtSignals.Local);
                    Expect(remote.Look == CourtCloset.Look && CountMarks("Court spray") == count, "peer initial appearance");
                    CourtSignals.Send(10);
                    remote.Receive(CourtSignals.Local);
                    remote.Receive(CourtSignals.Local);
                    Expect(CountMarks("Court spray") == count + 1, "peer receives new spray once");
                }
                finally { other.SetActive(false); Object.Destroy(other); }
            }
            finally { actor.SetActive(false); Object.Destroy(actor); Object.Destroy(floor); }
        }

        static int CountMarks(string wanted)
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.name == wanted) n++;
            return n;
        }

        static void CheckProps(string folder)
        {
            foreach (var name in new[] { "Sphere.fbx", "Cylinder.fbx", "Cube.fbx", "Quad.fbx" })
                File.AppendAllText(report, name + " " + Resources.GetBuiltinResource<Mesh>(name).bounds + Environment.NewLine);
            var host = new GameObject("Court checks camera");
            var camera = host.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << 30;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.49f, .36f, .28f);
            camera.orthographic = true;
            var target = RenderTexture.GetTemporary(720, 720, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            var image = new Texture2D(720, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = 1f;
                foreach (int id in new[] { 1, 2, 3, 4, 5, 8 })
                {
                    bool blade = id < 4;
                    var prop = blade ? CourtProps.Sword(id, 30) : CourtProps.Mount(id, 30);
                    try
                    {
                        var root = prop.Root;
                        root.position = new Vector3(1000, 200, 1000);
                        var draws = root.GetComponentsInChildren<MeshRenderer>();
                        Expect(draws.Length >= 2 && root.GetComponentInChildren<Collider>() == null
                            && root.GetComponentInChildren<Rigidbody>() == null && (!blade || prop.Steel != null), "render-only model " + id);
                        var bounds = draws[0].bounds;
                        foreach (var r in draws) bounds.Encapsulate(r.bounds);
                        camera.orthographicSize = bounds.extents.magnitude * 1.05f;
                        var dir = blade ? new Vector3(3, 1, -7) : new Vector3(6, 3, 7);
                        host.transform.position = bounds.center + dir;
                        host.transform.LookAt(bounds.center);
                        camera.Render();
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, 720, 720), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(folder, "wear-" + id + ".png"), image.EncodeToPNG());
                    }
                    finally { prop.Root.gameObject.SetActive(false); prop.Dispose(); }
                }
            }
            finally
            {
                RenderTexture.active = was;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
                Object.Destroy(host);
            }
        }
    }
}
