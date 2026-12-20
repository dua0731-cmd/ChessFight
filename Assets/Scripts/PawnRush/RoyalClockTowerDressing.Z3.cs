using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Z3, the tower's upper part (ct-upper, R1098, 2026-12-14): the bell loft ③, the louvres, the top with the noon chime
    // hammers ④, the north dial ⑤ with its minute hand, the porch, the gate tower, the bridge and the exit gate ⑥
    // (ArtSource/PawnRush/RoyalClockTowerModels/ct_z3_*.py, lightened as ct_z3_all_lite.blend and written by
    // ct_z3_export.py). Static parts hang on Content (the builder's frame). The parts a device moves hang on its objects, in
    // their frames: the great bell's hammer, each chime lever, each chime bell (on its pins, 12-19), each louvre slat, the
    // minute hand and its spade.
    // Warnings (Hang.warn): the walked beams follow their tops (the bell's ring paints them), the hammer its head, the
    // spade the builder's spade. Z3Follow (below) does what Hang.warn cannot: a slat shows the warning look only while
    // LouvreWindow paints the builder's board red (it is orange open and slate shut, both no warning), and a lever's catch
    // turns gold when ChimeHammers paints the builder's catch gold (a crossed good lever).
    // Left as the builder's pictures: the numerals' signs on the face, the people, the bell roofs and their outer walls
    // (Z1's), the bridge carpet, the course's markers.
    public sealed partial class RoyalClockTowerDressing
    {
        const string Z3 = "z3";

        static readonly Hang[] Z3Static =
        {
            new Hang { zone = Z3, model = "z3_bell_loft", covers = new[]
            {
                "CT bell frame north beam", "CT north beam's iron housing", "CT north housing's cap",
                "CT bell frame east beam", "CT east beam's iron housing", "CT east housing's cap",
                "CT frame strut (west)", "CT frame strut (south)",
                "CT great bell (*", "CT great bell's headstock", "CT striking train",
                "CT louvres' bracket", "CT bracket's corbel",
            } },
            new Hang { zone = Z3, model = "z3_walked_beams",
                       covers = new[] { "CT bell frame west beam*", "CT bell frame south beam*", "CT bell frame tie beam*" },
                       warn = new[] { "CT bell frame west beam*", "CT bell frame south beam*", "CT bell frame tie beam*" } },
            new Hang { zone = Z3, model = "z3_top", covers = new[]
            {
                "CT top south walk*", "CT top north walk", "CT row beam*",
                "CT bell well's kerb", "CT south walk's rail by the roof", "CT north walk's rail by the roof",
                "CT net under the hammers", "CT net rope",
                "CT chime bell's hanger",
            } },
            new Hang { zone = Z3, model = "z3_louvre_frame", covers = new[] { "CT louvre jamb", "CT louvre cord" } },
            new Hang { zone = Z3, model = "z3_dial", covers = new[]
            {
                "CT north dial", "CT dial's rim", "CT numeral ledge*", "CT hour hand", "CT dial's boss",
            } },
            new Hang { zone = Z3, model = "z3_porch", covers = new[]
            {
                "CT bridge porch", "CT porch west wall", "CT porch east wall", "CT porch eave (west)", "CT porch eave (east)",
            } },
            new Hang { zone = Z3, model = "z3_gate_tower", covers = new[]
            {
                "CT gate tower west wall", "CT gate tower east wall", "CT gate tower south wall",
                "CT gate tower south wall (over the porch)", "CT gate tower north wall (over the arch)",
                "CT gate tower roof*", "CT gate tower parapet*", "CT gate tower cap*", "CT gate tower finial",
            } },
            new Hang { zone = Z3, model = "z3_bridge", covers = new[]
            {
                "CT upper palace bridge", "CT bridge rail (west)", "CT bridge rail (east)", "CT bridge pier",
            } },
            new Hang { zone = Z3, model = "z3_exit_gate", covers = new[] { "CT exit gate post", "CT exit gate lintel" } },
        };

        static readonly Hang[] Z3Devices = Z3DeviceHangs();

        static Hang[] Z3DeviceHangs()
        {
            var list = new System.Collections.Generic.List<Hang>
            {
                new Hang { zone = Z3, model = "z3_bell_hammer", on = "CT great bell's hammer", under = "CT great bell's hammer",
                           covers = new[] { "CT hammer arm", "CT hammer head" }, warn = new[] { "CT hammer head" } },
                new Hang { zone = Z3, model = "z3_minute_hand", on = "CT minute hand's arbor", under = "CT minute hand's arbor",
                           covers = new[] { "CT minute hand blade", "CT minute hand tail" } },
                new Hang { zone = Z3, model = "z3_minute_spade", on = "CT minute hand's arbor", under = "CT minute hand's arbor",
                           covers = new[] { "CT minute hand spade" }, warn = new[] { "CT minute hand spade" } },
            };
            // the ten levers: one FBX, each in its own lever's frame (it turns about its axle)
            for (int row = 1; row <= 5; row++)
                foreach (var side in new[] { "west", "east" })
                {
                    string lever = "CT chime lever " + row + " " + side;
                    list.Add(new Hang { zone = Z3, model = "z3_chime_lever", on = lever, under = lever,
                                        covers = new[] { "CT chime lever", "CT chime hammer head" } });
                }
            // the ten chime bells (12-19): one FBX, each in its own bell's frame on its pins (it swings - ChimeBells)
            for (int row = 1; row <= 5; row++)
                foreach (var side in new[] { "west", "east" })
                {
                    string bell = "CT chime bell " + row + " " + side;
                    list.Add(new Hang { zone = Z3, model = "z3_chime_bell", on = bell, under = bell,
                                        covers = new[] { "CT chime bell", "CT chime bell's crown" } });
                }
            // the seven slats: one FBX, each in its own slat's frame (they tilt open and lie flat shut)
            for (int k = 1; k <= 7; k++)
            {
                string slat = "CT louvre slat " + k;
                list.Add(new Hang { zone = Z3, model = "z3_louvre_slat", on = slat, under = slat,
                                    covers = new[] { slat + " board" } });
            }
            // the ten catches: one FBX on each builder catch picture (followed by Z3Follow)
            list.Add(new Hang { zone = Z3, model = "z3_chime_catch", on = "CT chime lever's catch",
                                covers = new[] { "CT chime lever's catch" } });
            return list.ToArray();
        }

        // After dressing: the slats' red warning and the catches' gold, read from the builder's covered pictures.
        static readonly Action<RoyalClockTowerDressing> Z3AfterDress = d =>
        {
            for (int k = 1; k <= 7; k++)
                foreach (var slat in d.FindAll("CT louvre slat " + k))
                {
                    var board = slat.Find("CT louvre slat " + k + " board");
                    var model = ModelOn(slat, "z3_louvre_slat");
                    if (board != null && model != null && board.TryGetComponent<Renderer>(out var r))
                        slat.gameObject.AddComponent<Z3Follow>().Watch(r, model, Z3Follow.Kind.RedWarns);
                }
            var gold = Resources.Load<Material>(MaterialFolder + "CT_Gold");
            foreach (var host in d.FindAll("CT chime lever's catch"))
            {
                var model = ModelOn(host, "z3_chime_catch");
                if (model != null && host.TryGetComponent<Renderer>(out var r))
                    host.gameObject.AddComponent<Z3Follow>().Watch(r, model, Z3Follow.Kind.ChangedGilds, gold);
            }
        };

        // One covered builder picture read each frame for one hung model.
        sealed class Z3Follow : MonoBehaviour
        {
            public enum Kind { RedWarns, ChangedGilds }

            Renderer source;
            Transform model;
            Kind kind;
            Material rest, gold, last;
            List<Renderer> views;
            Material[][] own;
            bool on;

            public void Watch(Renderer src, Transform hungModel, Kind k, Material gilt = null)
            {
                source = src;
                model = hungModel;
                kind = k;
                gold = gilt;
                rest = src.sharedMaterial;
            }

            void LateUpdate()
            {
                if (source == null || model == null) return;
                var m = source.sharedMaterial;
                if (m == last) return;
                last = m;
                bool now = kind == Kind.RedWarns
                    ? m != null && m.name.StartsWith("M_ClockComb", StringComparison.Ordinal)
                    : m != null && m != rest;
                if (now == on) return;
                on = now;
                if (views == null)
                {
                    views = new List<Renderer>(model.GetComponentsInChildren<Renderer>(true));
                    own = new Material[views.Count][];
                    for (int i = 0; i < views.Count; i++) own[i] = views[i].sharedMaterials;
                }
                if (kind == Kind.RedWarns)
                {
                    PortraitGalleryWarnLook.Set(views, on ? 1f : 0f, on ? WarnUrgency : 0f);
                    return;
                }
                for (int i = 0; i < views.Count; i++)
                {
                    if (views[i] == null) continue;
                    if (!on || gold == null) { views[i].sharedMaterials = own[i]; continue; }
                    var mats = new Material[own[i].Length];
                    for (int j = 0; j < mats.Length; j++) mats[j] = gold;
                    views[i].sharedMaterials = mats;
                }
            }
        }
    }
}
