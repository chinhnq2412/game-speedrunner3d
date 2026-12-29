using System.Collections.Generic;
using System.Linq;
using GameFactory.GameKit.Runtime;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Swing Yard in the scene: the automatic player gets through, the picture shows the bolsters that the rules have and warns of them in time,
    /// and neither they nor their portals ever stand between the camera and Tavi, also after they have swept him off.
    /// </summary>
    public sealed class SwingWorldTests : WorldFixture
    {
        // In the rest before the second group, and in the middle of that group.
        private const float Rest = 40f, Under = 59f;
        private const float HalfPad = 0.8f;

        private SwingView _view;

        private SwingView View => _view != null ? _view : _view = ViewOf<SwingView>(AreaId.Zone8);

        private SwingData Swing => Session.Course.Data(AreaId.Zone8).swing;

        /// <summary>V4 for zone 8: the automatic player waits in the rests, runs as the way opens, and takes the prize on plaza 8.</summary>
        /// <param name="level">Level, held.</param>
        [TestCase(29)]
        [TestCase(36)]
        [TestCase(52)]
        public void TheYardCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza7).go;
            Stage.Enter(AreaId.Plaza7, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza8;
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "swept off at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza8));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(8)), "Medals");
            TestContext.WriteLine("level " + level + ": " + Session.Rules.ZoneTimes[7] + " s in zone 8");
        }

        /// <summary>
        /// In every step the pads of each group hang where the rules have them, its lamps say what they do, and the ring closes in the last
        /// moments before the way opens. Shades lie on the deck alone. With less motion there is no trail.
        /// </summary>
        /// <param name="still">The setting.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ThePictureShowsTheBolstersOfTheRules(bool still)
        {
            Session.Progress.ApplySettings(data => data.lessMotion = still);
            Stage.Enter(AreaId.Zone8, Rest);
            SwingData swing = Swing;
            float deck = Session.Course.ToWorld(AreaId.Zone8, 0f, 0f).X;
            int lit = 0, shaded = 0;
            for (float time = 0f; time < 2f * swing.period; time += Dt)
            {
                Stage.Step();
                for (int group = 0; group < swing.groups.Length; group++)
                {
                    SwingPhase phase = SwingClock.PhaseOf(swing, Session.Danger.SwingTime, group);
                    string where = "group " + group + ", " + time;
                    Transform arms = Arms(group);
                    Vector3 pad = arms.TransformPoint(swing.arm * Vector3.down);
                    V3 middle = Session.Course.ToWorld(AreaId.Zone8, swing.groups[group].bolsters[0], phase.U);
                    Assert.That(Vector3.Distance(pad, new Vector3(middle.X, middle.Y + phase.Height, middle.Z)), Is.LessThan(0.02f), "the pad, " + where);
                    Assert.That(View.Lamps.SignOf(group), Is.EqualTo(SwingView.SignOf(phase)), "the lamps, " + where);
                    Assert.That(View.Lamps.RingOf(group) > 0f, Is.EqualTo(phase.Blocked && phase.OpensIn < LampFaces.RingLasts), "the ring, " + where);
                    var trail = arms.GetChild(0).GetComponent<Renderer>();
                    Assert.That(trail.enabled && still, Is.False, "less motion, " + where);
                    if (trail.enabled)
                    {
                        lit++;
                        Assert.That(trail.transform.localScale.x, Is.EqualTo(phase.Speed < 0f ? 1f : -1f), "behind the pads, " + where);
                    }
                }

                SwingPhase next = SwingClock.PhaseOf(swing, Session.Danger.SwingTime, 1);
                if (Mathf.Abs(next.U) < 2f)
                {
                    shaded++;
                    Assert.That(View.Shades.Count, Is.GreaterThanOrEqualTo(swing.groups[1].bolsters.Length), "a shade below each pad over the road, " + time);
                }

                Assert.That(View.Shades.Cards.Take(View.Shades.Count * 12).All(corner => Mathf.Abs(corner.Position.x - deck) < 3.001f), Is.True, "on the deck, " + time);
            }

            Assert.That(shaded, Is.GreaterThan(20));
            Assert.That(lit > 0, Is.EqualTo(!still), "trails were seen");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "a rest is safe");
        }

        /// <summary>The first and the last row below each group are coral, all across and from the first picture on, also in the run after.</summary>
        [Test]
        public void CoralRowsSayWhereTheBolstersSwing()
        {
            for (int run = 0; run < 2; run++)
            {
                Stage.Enter(AreaId.Zone8, Rest);
                foreach (SwingGroupData group in Swing.groups)
                {
                    foreach (float u in new[] { -2.5f, 0f, 2.5f })
                    {
                        string where = "run " + run + ", from m " + group.from + ", u " + u;
                        Assert.That(CoralAt(group.from + 1f, u), Is.EqualTo(1f).Within(0.01f), "first row, " + where);
                        Assert.That(CoralAt(group.to - 1f, u), Is.EqualTo(1f).Within(0.01f), "last row, " + where);
                        Assert.That(CoralAt(group.from + 5f, u), Is.Zero, "between them, " + where);
                        Assert.That(CoralAt(group.from - 1f, u), Is.Zero, "before them, " + where);
                    }
                }
            }
        }

        /// <summary>A pause holds the bolsters, and afterwards they go on where they were.</summary>
        [Test]
        public void APauseHoldsTheBolsters()
        {
            Stage.Enter(AreaId.Zone8, Rest);
            Stage.Run(1.3f);
            Session.Command(UiCommand.Pause, 0);
            Stage.Step();
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            double at = Session.Danger.SwingTime;
            Quaternion turn = Arms(1).localRotation;
            Stage.Run(2f);
            Assert.That(Session.Danger.SwingTime, Is.EqualTo(at));
            Assert.That(Quaternion.Angle(Arms(1).localRotation, turn), Is.LessThan(0.01f));
            Session.Command(UiCommand.Resume, 0);
            Assert.That(Stage.RunUntil(() => Session.Danger.SwingTime > at, 5f), Is.GreaterThan(0f), "they go on");
            Assert.That(Session.Danger.SwingTime - at, Is.LessThan(2.5f * Dt), "and leave nothing out");
        }

        /// <summary>
        /// 0.9 s before nobody gets through, the whoosh warns quietly, its picture shows the side from which the pads come, and the arrow points
        /// at the nearest one until the way opens. As they cross it is heard once more, louder. Far from a group nothing warns.
        /// </summary>
        [Test]
        public void HeIsWarnedInTime()
        {
            Session.Progress.ApplySettings(data => data.soundCaptions = true);
            Stage.Enter(AreaId.Zone8, Rest);
            SwingData swing = Swing;
            var kit = Object.FindFirstObjectByType<AudioCueService>();
            SwingPhase Next() => SwingClock.PhaseOf(swing, Session.Danger.SwingTime, 1);
            Assert.That(Stage.RunUntil(() => !Next().Blocked && !Next().Warns, 5f), Is.GreaterThan(0f), "an open way");
            Stage.Step();
            Assert.That(Session.Hud.DangerNear, Is.False);
            kit.ClearHistory();
            Assert.That(Stage.RunUntil(() => Next().Warns, 3f), Is.GreaterThan(0f));
            AudioCueRequest warns = kit.History.Single(cue => cue.Id == SoundBoard.SwingPass);
            Assert.That(Session.Hud.Caption, Is.EqualTo(SoundCaption.Swing));
            Assert.That(Session.Hud.DangerNear, Is.True, "the arrow");
            float side = Mathf.Sign(Next().U);
            Assert.That(Mathf.Sign(Session.Tavi.Feet.X - Session.Hud.DangerAt.X), Is.EqualTo(side), "plus is to the left, which is -X");
            Assert.That(Session.Hud.DangerAt.Z, Is.EqualTo(Session.Course.ToWorld(AreaId.Zone8, swing.groups[1].bolsters[0], 0f).Z).Within(0.01f));
            kit.ClearHistory();
            Assert.That(Stage.RunUntil(() => Next().Blocked, 3f), Is.EqualTo(swing.warn).Within(2f * Dt), "seconds of warning");
            Assert.That(Mathf.Sign(Next().U), Is.EqualTo(side), "they come from there");
            AudioCueRequest passes = kit.History.Single(cue => cue.Id == SoundBoard.SwingPass);
            Assert.That(passes.Volume, Is.GreaterThan(1.5f * warns.Volume));
            Assert.That(Stage.RunUntil(() => !Session.Hud.DangerNear, 3f), Is.EqualTo((float)SwingClock.BlockedSeconds(swing)).Within(2f * Dt), "the arrow goes as the way opens");
        }

        /// <summary>
        /// A pad sweeps him off the deck: one pulse and no cloud with a pulse of its own afterwards, and from the end of its way on the camera stands
        /// where neither pads nor arms nor legs come, also behind the panel, while the bolsters go on.
        /// </summary>
        /// <param name="m">Where he stands along the zone.</param>
        /// <param name="u">And across.</param>
        [TestCase(Under, 0f)]
        [TestCase(14f, 2f)]
        [TestCase(63f, -2f)]
        [TestCase(226f, 1f)]
        public void TheCameraStaysOutOfTheirWay(float m, float u)
        {
            Stage.Enter(AreaId.Zone8, Rest);
            int group = SwingClock.GroupAt(Swing, m);
            Assert.That(Stage.RunUntil(() => SwingView.SignOf(SwingClock.PhaseOf(Swing, Session.Danger.SwingTime, group)) == LampSign.Go, 5f), Is.GreaterThan(0f), "the way opens");
            Stage.Put(AreaId.Zone8, m, u, 0f);
            Stage.Step();
            Stage.Cut();
            var pulses = new[] { HapticPulse.Light, HapticPulse.Medium, HapticPulse.Double, HapticPulse.Heavy };
            var room = new SwingRoom(Session.Course);
            int[] before = pulses.Select(Session.Haptics.Played).ToArray();
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 3f), Is.GreaterThan(0f), "a pad comes to him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Swing));
            Stage.Run(KnockOutTimeline.CameraDone);
            for (float time = 0f; time < 2f * Swing.period; time += Dt)
            {
                Stage.Step();
                Assert.That(room.IsFree(Point(Stage.View.Eye), 0.2f), Is.True, "the camera " + time + " s after its way");
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result));
            int[] played = pulses.Select((pulse, i) => Session.Haptics.Played(pulse) - before[i]).ToArray();
            Assert.That(played, Is.EqualTo(new[] { 0, 0, 0, 1 }), "light, medium, double, heavy");
        }

        /// <summary>
        /// No bolster ever covers him: on a run through the yard, in every step, the line from the camera to him meets no solid group but the one in
        /// which he is, and that one is always solid.
        /// </summary>
        /// <param name="level">Level, held.</param>
        /// <param name="area">The zone: also zone 9, where on the climb each bolster is a piece of its own.</param>
        /// <param name="from">Metres along it where he starts, on firm ground.</param>
        /// <param name="to">Metres along it behind the last bolster.</param>
        [TestCase(29, AreaId.Zone8, 4f, 239f)]
        [TestCase(36, AreaId.Zone8, 4f, 239f)]
        [TestCase(44, AreaId.Zone9, 297f, 385f)]
        public void NoBolsterHidesHim(int level, AreaId area, float from, float to)
        {
            if (area == AreaId.Zone9)
            {
                NeedZone9();
            }

            Stage.HeldLevel = level;
            Stage.Enter(area, from);
            SwingData swing = Session.Course.Data(area).swing;
            SwingView view = ViewOf<SwingView>(area);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            var hidden = new List<string>();
            int gave = 0;
            Stage.Drive(pilot, () =>
            {
                RunnerState tavi = Session.Tavi;
                for (int group = 0; group < swing.groups.Length && tavi.Area == area; group++)
                {
                    float opacity = view.OpacityOf(group);
                    gave += opacity < 0.5f ? 1 : 0;
                    if (group == SwingClock.GroupAt(swing, tavi.M))
                    {
                        Assert.That(opacity, Is.EqualTo(1f), "his group is solid, m " + tavi.M);
                    }
                    else if (opacity >= 0.5f && Covers(view, swing, group, Point(Stage.View.Eye), Point(tavi.Feet) + Vector3.up))
                    {
                        hidden.Add("group " + group + ", he at m " + tavi.M + ", opacity " + opacity);
                    }
                }

                return tavi.Area != area || tavi.M > to || Session.Phase == RunPhase.KnockOut;
            }, 60f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone).Or.EqualTo(RunPhase.Plaza), "not swept off at m " + Session.Tavi.M);
            Assert.That(Session.Tavi.Area > area || Session.Tavi.M > to, Is.True, "he gets through");
            Assert.That(string.Join("\n", hidden), Is.Empty);
            TestContext.WriteLine("steps in which a group gave way: " + gave);
        }

        /// <summary>Calm dangers that were switched on before the gate slow the bolsters down there and move none of them.</summary>
        [Test]
        public void CalmDangersComeWithoutALeap()
        {
            GoData go = Session.Course.Data(AreaId.Plaza7).go;
            Stage.Enter(AreaId.Plaza7, go.lineM - 0.5f, go.u);
            Session.Progress.ApplySettings(data => data.calmDangers = true);
            Stage.Head(0f);
            double before = Session.Danger.SwingTime;
            float most = 0f, last = 0f;
            Assert.That(Stage.RunUntil(
                () =>
                {
                    last = (float)(Session.Danger.SwingTime - before);
                    most = Mathf.Max(most, Mathf.Abs(last));
                    before = Session.Danger.SwingTime;
                    return Session.Tavi.Area == AreaId.Zone8 && Session.Tavi.M > 1f;
                },
                6f), Is.GreaterThan(0f), "he runs through the gate");
            Assert.That(most, Is.LessThan(1.01f * Dt), "seconds of the bolsters in a step");
            Assert.That(last, Is.EqualTo(DangerClock.CalmPace * Dt).Within(1e-4f), "calm behind the gate");
        }

        /// <summary>The meshes whose places are written while the game runs are never left out of the picture at the end of the road.</summary>
        [Test]
        public void ShadesAreDrawnToTheEndOfTheRoad()
        {
            Stage.Enter(AreaId.Zone8, Rest);
            Stage.Run(0.5f);
            var end = new Vector3(0f, 0f, 2400f);
            foreach (Component shades in new Component[] { View.Shades, Object.FindFirstObjectByType<FootShades>() })
            {
                Assert.That(shades.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds.Contains(end), Is.True, shades.name);
            }

            // The marks of the tyres rest while their hill is far away; there are two hills with tyres. The search leaves out what is made when the
            // game starts, so each hill is asked for its own.
            TyreView[] hills = Object.FindObjectsByType<TyreView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(hills, Has.Length.EqualTo(Session.Course.LastZone < Road.ZoneCount ? 1 : 2), "hills with tyres");
            Component[] marks = hills.Select(hill => (Component)hill.Marks).ToArray();
            Assert.That(marks, Has.None.Null, "marks of the tyres");
            Component snow = Object.FindFirstObjectByType<SnowKick>(FindObjectsInactive.Include), trails = Object.FindFirstObjectByType<RunnerTrails>(FindObjectsInactive.Include);
            Assert.That(snow, Is.Not.Null, "snow");
            Assert.That(trails, Is.Not.Null, "trails");
            foreach (Component moving in marks.Append(snow).Append(trails))
            {
                foreach (MeshFilter part in moving.GetComponentsInChildren<MeshFilter>(true).Where(part => part.sharedMesh != null))
                {
                    Assert.That(part.sharedMesh.bounds.Contains(end), Is.True, moving.name + ", " + part.name);
                }
            }
        }

        private Transform Arms(int group)
        {
            return View.transform.Find("Group " + (group + 1));
        }

        private float CoralAt(float m, float u)
        {
            V3 at = Session.Course.ToWorld(AreaId.Zone8, m, u);
            int key = Stage.Floor.FindKey(AreaId.Zone8, at.X, at.Z);
            Assert.That(key, Is.GreaterThanOrEqualTo(0), "a key at m " + m + ", u " + u);
            return StateOf(key).Coral;
        }

        // Whether a pad of a group touches the line between two points, in steps of a few centimetres.
        private static bool Covers(SwingView view, SwingData swing, int group, Vector3 eye, Vector3 chest)
        {
            float[] bolsters = swing.groups[group].bolsters;
            for (int k = 0; k < bolsters.Length; k++)
            {
                // One piece for the group, or on a climb one for each bolster.
                string name = "Group " + (group + 1);
                Transform whole = view.transform.Find(name);
                Transform arms = whole != null ? whole : view.transform.Find(name + ", bolster " + (k + 1));
                Vector3 pad = arms.TransformPoint(new Vector3(0f, -swing.arm, whole != null ? bolsters[k] - bolsters[0] : 0f));
                for (int i = 0; i <= 200; i++)
                {
                    Vector3 at = Vector3.Lerp(eye, chest, i / 200f);
                    if (Mathf.Abs(at.z - pad.z) < 0.5f * swing.length && new Vector2(at.x - pad.x, at.y - pad.y).magnitude < HalfPad)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static Vector3 Point(V3 at)
        {
            return new Vector3(at.X, at.Y, at.Z);
        }
    }
}
