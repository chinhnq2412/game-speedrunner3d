using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// T13, the second half: the reader of the game finds a value in every field that an area needs, and the ten tops are the colours
    /// the owner chose. That both readers agree is tested in <see cref="RoadDataTests"/>; a field that a file forgot is empty for both.
    /// "closedAt" of zone 2 and "go.shutFrom" of the plaza are not asked for: 0 is their value for a road that goes on.
    /// </summary>
    public sealed class RequiredDataTests
    {
        // Path of the field = smallest length of the list, or nothing for one value. A star stands for every entry of a list.
        private static readonly Dictionary<string, string[]> Required = new Dictionary<string, string[]>
        {
            ["hall"] = new[]
            {
                "palette", "keyFactor", "deck.centre=2", "deck.radius", "deck.neckHalfWidth", "deck.neckToY", "alcoves=2", "alcoves.*.at=2",
                "alcoves.*.radius", "spawns=3", "spawns.*.id", "spawns.*.at=2", "bays=3", "bays.*.id", "bays.*.at=2", "bays.*.owner",
                "bayRadius", "stands=5", "stands.*.id", "stands.*.at=2", "props=4", "props.*.id", "props.*.at=2", "gate.at=2", "gate.opening",
                "gate.header", "gate.post", "blockers=5", "blockers.*.id", "blockers.*.radius", "keys.rowDepth", "keys.field.maxRadius",
                "keys.field.lockedHalfWidth", "keys.arrowsY=5", "keys.loop.inner", "keys.loop.outer", "keys.loop.count", "keys.rim.inner",
                "keys.rim.outer", "keys.rim.count", "keys.alcove.radius", "keys.alcove.count", "light.height", "light.turn", "light.sky",
                "crew.loopRadius", "crew.loopSpacing", "crew.loopMax", "crew.restRadius", "crew.apronM=2", "crew.apronU=2", "crew.openings=3",
                "crew.openings.*.spawn", "crew.openings.*.places=8", "crew.openings.*.few=3"
            },
            ["zone1"] = new[]
            {
                "palette", "keyFactor", "originZ", "length", "basinDepth", "returnTime", "islands=6", "islands.*.id", "islands.*.m=2",
                "islands.*.width", "islands.*.rows", "islands.*.tall=2", "islands.*.returnKey=2", "islands.*.earlyReturn=2",
                "islands.*.landing", "islands.*.takeoff", "light.height", "light.turn", "light.sky", "crew.laneOffset=6", "crew.readM=5",
                "crew.entryM=5", "crew.lipPause", "crew.firstVisit.visits", "crew.firstVisit.cast=5", "crew.firstVisit.front",
                "crew.firstVisit.frontM", "crew.firstVisit.frontLeavesAt", "crew.firstVisit.waiter", "crew.firstVisit.waiterAt=2",
                "crew.firstVisit.waiterLeavesAt", "crew.firstVisit.fallGap"
            },
            ["plaza"] = new[]
            {
                "palette", "keyFactor", "length", "width", "rows", "bank.m", "bank.u", "bank.diameter", "bank.dwell", "bank.column", "go.lineM",
                "go.u", "go.opening", "go.header", "go.barM=2", "go.barU=2", "chevronRows=3", "chevronU=2", "leaveOut.bank", "leaveOut.goBar",
                "backBarrierM", "crew.waitM=2", "crew.waitU=2", "crew.goU=2", "crew.apronM=2", "crew.apronU=2"
            },
            ["zone2"] = new[]
            {
                "palette", "keyFactor", "originZ", "length", "width", "threshold", "firstRowM", "rows", "boxes=4", "boxes.*.id",
                "boxes.*.line", "boxes.*.spot=2", "boxes.*.fence", "boxes.*.mouth=2", "practice=2", "fence.height", "fence.thickness",
                "klonk.demoLock", "klonk.demoLand", "klonk.demoFree", "klonk.walk", "klonk.walkSpeed", "klonk.follow", "klonk.lockTime",
                "klonk.stuck", "klonk.springBack", "klonk.ring", "klonk.bootRadius", "klonk.clampU", "klonk.height", "klonk.keepFromArch",
                "klonk.ringFromArch", "light.height", "light.turn", "light.sky", "crew.entryM=4", "crew.besideU=2", "crew.keepFromRing",
                "crew.waitPastLine=2"
            },
            ["zone3"] = new[]
            {
                "palette", "keyFactor", "originZ", "length", "width", "ramp.from", "ramp.to", "ramp.degrees", "ramp.run", "ramp.rise",
                "ramp.speedShare", "lanes.count", "lanes.width", "lanes.seam", "lanes.firstU", "shelters=3", "shelters.*.m", "shelters.*.lane",
                "shelters.*.length", "tyres.diameter", "tyres.width", "tyres.speed", "tyres.period", "tyres.spacing", "tyres.startM=4",
                "tyres.spawnM", "tyres.firstSpawn", "tyres.grabM", "tyres.loop=7", "tyres.bandLength", "gantriesM=2", "light.height",
                "light.turn", "light.sky", "crew.readM=3", "crew.entryM=4"
            },

            // The light of zone 8 stands exactly over the road ahead: its turn is 0, and so it is not asked for.
            ["zone4"] = Zone("parts=17", "light.turn"),
            ["zone5"] = Zone("parts=1", "light.turn"),
            ["zone6"] = Zone("parts=8", "light.turn"),
            ["zone7"] = Zone("parts=3", "light.turn", "bends.m=2", "bends.value=2", "climb.m=2", "climb.value=2"),
            ["zone8"] = Zone("parts=13", "swing.period", "swing.arm", "swing.pivot", "swing.degrees", "swing.length", "swing.thick", "swing.half", "swing.first", "swing.lag",
                "swing.warn", "swing.groups=6", "swing.groups.*.from", "swing.groups.*.to", "swing.groups.*.bolsters=2"),
            ["zone9"] = Zone("parts=8", "light.turn", "climb.m=2", "climb.value=2", "ramp.from", "ramp.to", "ramp.degrees", "ramp.run", "ramp.rise", "ramp.speedShare",
                "bends.m=2", "bends.value=2", "tyres.diameter", "tyres.width", "tyres.speed", "tyres.period", "tyres.spacing", "tyres.startM=3",
                "tyres.spawnM", "tyres.firstSpawn", "tyres.loop=4", "tyres.bandLength", "wind.speed", "wind.gust", "wind.calm", "wind.spin", "wind.first", "wind.from", "wind.every",
                "wind.length", "wind.push=2", "wind.railed", "press.open", "press.shake", "press.drop", "press.down", "press.lag", "press.from", "press.every", "press.length", "press.count",
                "press.heads", "belts.forward", "belts.back", "belts.period", "belts.warn", "belts.slot", "belts.roller", "belts.blocks=2", "belts.blocks.*.m", "belts.blocks.*.length",
                "belts.blocks.*.order=1", "fade.wait", "fade.speed", "fade.touched", "fade.back", "fade.sections=1", "fade.sections.*.from", "fade.sections.*.to", "swing.period", "swing.arm",
                "swing.pivot", "swing.degrees", "swing.length", "swing.thick", "swing.half", "swing.first", "swing.warn", "swing.groups=2", "swing.groups.*.from", "swing.groups.*.to",
                "swing.groups.*.bolsters=2", "beacons.m=5", "beacons.back=5", "beacons.bars", "chase.from", "chase.behind", "chase.speed", "chase.stride", "chase.throws=3", "chase.flight",
                "chase.ring", "chase.glove", "chase.arc"),

            // The Crown has the light of the zone before it, as the plazas have.
            ["crown"] = new[]
            {
                "palette", "keyFactor", "originZ", "length", "width", "backBarrierM", "parts=1", "parts.*.m=2", "parts.*.width", "parts.*.rows", "steps.m", "steps.depth", "steps.rise", "steps.count"
            }
        };

        /// <summary>No area lacks a value that the game reads from it.</summary>
        /// <param name="id">Id of the area file.</param>
        [Test]
        public void EveryAreaHasItsValues([ValueSource(nameof(Ids))] string id)
        {
            AreaData area = AreaFiles.ReadAreas(new[] { Text("Areas/" + id + ".json") })[0];
            var missing = new List<string>();
            foreach (string rule in Required[id])
            {
                string[] parts = rule.Split('=');
                Look(area, parts[0].Split('.'), 0, parts.Length > 1 ? int.Parse(parts[1]) : 0, parts[0], missing);
            }

            Assert.That(area.id, Is.EqualTo(id));
            Assert.That(missing, Is.Empty);
        }

        /// <summary>Every key has its place, its size, its kind and its letter; what only some files have is there for all keys or for none.</summary>
        /// <param name="id">Id of the area.</param>
        [Test]
        public void EveryKeyHasItsValues([ValueSource(nameof(Ids))] string id)
        {
            KeyData keys = AreaFiles.ReadKeys(new[] { Text("Keys/keys-" + id + ".json") })[0];
            Assert.That(keys.area, Is.EqualTo(id));

            // The plaza is the smallest area and has 78 (plan 7, script 3).
            Assert.That(keys.count, Is.GreaterThanOrEqualTo(78), "keys");
            foreach ((string name, Array list) in new (string, Array)[]
            {
                ("m", keys.m), ("u", keys.u), ("halfM", keys.halfM), ("halfU", keys.halfU), ("kind", keys.kind), ("glyph", keys.glyph)
            })
            {
                Assert.That(list?.Length, Is.EqualTo(keys.count), name);
            }

            foreach ((string name, Array list) in new (string, Array)[]
            {
                ("bend", keys.bend), ("turn", keys.turn), ("tiltM", keys.tiltM), ("tiltU", keys.tiltU), ("lift", keys.lift)
            })
            {
                Assert.That(list == null || list.Length == 0 || list.Length == keys.count, Is.True, name + " has " + list?.Length + " of " + keys.count);
            }

            for (int i = 0; i < keys.count; i++)
            {
                Assert.That(keys.halfM[i] > 0.1f && keys.halfU[i] > 0.1f, Is.True, "size of key " + i);
            }
        }

        /// <summary>The ten tops, letter by letter, as the reader of the game gives them, and each of them for its own area.</summary>
        [Test]
        public void TheTopsAreTheOwnersColours()
        {
            PaletteData palette = JsonUtility.FromJson<PaletteData>(Text("Art/sr-palette.json").text);
            palette.Check();
            foreach ((string id, string group, string top) in new[]
            {
                ("hall", "hall", "#5B62B8"), ("zone1", "zone1", "#1A78C4"), ("plaza", "hall", "#5B62B8"), ("zone2", "zone2", "#14876B"),
                ("zone3", "zone3", "#9A4FCB"), ("zone4", "zone4", "#0F7D89"), ("zone5", "zone5", "#8B6A5B"), ("zone6", "zone6", "#C23898"),
                ("zone7", "zone7", "#5C7390"), ("zone8", "zone8", "#617A15"), ("zone9", "zone9", "#725DD9")
            })
            {
                AreaData area = AreaFiles.ReadAreas(new[] { Text("Areas/" + id + ".json") })[0];
                Assert.That(area.palette, Is.EqualTo(group), "the keys of " + id);
                Assert.That(palette.Group(area.palette).top, Is.EqualTo(top), id);
            }
        }

        private static IEnumerable<string> Ids => AreaReader.Ids;

        // What every zone needs whose floor is made of parts, and what this one needs besides.
        private static string[] Zone(params string[] more)
        {
            var rules = new List<string> { "palette", "keyFactor", "originZ", "length", "width", "parts.*.m=2", "parts.*.width", "parts.*.rows", "light.height", "light.sky" };
            rules.AddRange(more);
            return rules.ToArray();
        }

        private static TextAsset Text(string path)
        {
            return new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data", path))) { name = path };
        }

        private static void Look(object from, string[] path, int at, int least, string rule, List<string> missing)
        {
            if (from == null)
            {
                missing.Add(rule);
                return;
            }

            if (at == path.Length)
            {
                bool empty = from is Array list ? list.Length < Mathf.Max(1, least)
                    : from is string text ? text.Length == 0
                    : Convert.ToDouble(from) == 0.0;
                if (empty)
                {
                    missing.Add(rule + " is " + (from is Array some ? some.Length + " long" : "empty"));
                }

                return;
            }

            if (path[at] == "*")
            {
                foreach (object entry in (Array)from)
                {
                    Look(entry, path, at + 1, least, rule, missing);
                }

                return;
            }

            FieldInfo field = from.GetType().GetField(path[at]);
            Assert.That(field, Is.Not.Null, rule + ": the contract has no field " + path[at]);
            Look(field.GetValue(from), path, at + 1, least, rule, missing);
        }
    }
}
