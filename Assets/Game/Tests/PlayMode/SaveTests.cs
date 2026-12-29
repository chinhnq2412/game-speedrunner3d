using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using GameFactory.Core;
using GameFactory.Core.Unity;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>V16: what a player has earned is there again after the game was closed: level, sparks, Medals, shoes and settings.</summary>
    public sealed class SaveTests : WorldFixture
    {
        private const int Price = 4;
        private const float WriteSeconds = 10f;

        /// <summary>
        /// Trains, banks five times, buys the second pair of sneakers and changes the settings, all through the game; then the scene
        /// is loaded again with the same files.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EverythingEarnedIsThereAgain()
        {
            Session.Command(UiCommand.RingToggle, 0);
            Assert.That(Stage.RunUntil(() => Saved.level > 0, 15f), Is.GreaterThan(0f), "level 1 in the Spin Ring");
            Stage.Run(1.5f);
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Run(0.5f);
            for (int i = 1; i <= Price; i++)
            {
                Bank();
                Assert.That(Saved.medals, Is.EqualTo(i), "Medals after bank " + i);
            }

            Session.OpenHall("S2");
            Session.Command(UiCommand.BuySneakers, 2);
            Assert.That(Saved.sneakers, Is.EqualTo(2), "the second pair");
            Assert.That(Saved.medals, Is.EqualTo(0), "it costs the four Medals");
            Bank();
            Session.OpenHall("S1");
            Session.Command(UiCommand.SetLanguage, 1);
            Session.Command(UiCommand.SetCrew, 1);
            Session.Progress.ApplySettings(data =>
            {
                data.nameTags = false;
                data.calmCamera = true;
                data.sound = 0.4f;
                data.cameraSpeed = 1.5f;
            });
            Stage.Step();
            Assert.That(Saved.language, Is.EqualTo("vi"));
            Assert.That(Saved.sparks, Is.GreaterThan(0.0), "sparks on the way to the next level");

            var before = new ProgressData();
            ProgressService.Copy(Saved, before);
            Task write = Session.Progress.FlushAsync();
            float limit = Time.realtimeSinceStartup + WriteSeconds;
            while (!write.IsCompleted && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(write.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the game is on disk");
            IEnumerator open = Open();
            while (open.MoveNext())
            {
                yield return open.Current;
            }

            // Coming back is one more visit to the hall. Everything else is as it was.
            before.hallVisits++;
            Assert.That(Differences(before, Saved, "saved"), Is.Empty);
            Assert.That(Session.Hud.Level, Is.EqualTo(before.level), "level in the interface");
            Assert.That(Session.Hud.Medals, Is.EqualTo(1), "Medals in the interface");
        }

        /// <summary>What changes while he trains is on disk 10 s later at the latest, without anybody asking for it, and in one write.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator SparksAreWrittenWithinTenSeconds()
        {
            return Through(Script());

            IEnumerator Script()
            {
                // The marks for a new player are over: the Spin Ring ends the third one, and that would begin the 10 s before the first spark.
                for (int mark = 1; mark <= 7; mark++)
                {
                    Session.Command(UiCommand.TipSeen, mark);
                }

                Assert.That(Stage.RunUntil(() => !Service.IsDirty, 12f), Is.GreaterThanOrEqualTo(0f), "the marks are written");
                yield return Settled();
                int before = Service.Writes;
                Session.Command(UiCommand.RingToggle, 0);
                Assert.That(Stage.RunUntil(() => Saved.sparks > 0.0, 5f), Is.GreaterThan(0f), "the first step in the Spin Ring");
                Assert.That(Service.IsDirty && Service.Writes == before, Is.True, "it waits for more");
                Assert.That(Stage.RunUntil(() => Service.Writes > before, 12f), Is.InRange(9.8f, 10.1f), "seconds until it writes");
                Assert.That(Service.Writes, Is.EqualTo(before + 1));
                yield return Settled();
                yield return OnDisk();
            }
        }

        /// <summary>
        /// A prize and a purchase are written at once, each with one write. A zone that is cleared for the first time is written before, under its arch.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator APrizeAndAPurchaseAreWrittenAtOnce()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Settled();
                for (int i = 1; i <= Price; i++)
                {
                    int start = Service.Writes;
                    int before = start;
                    BankData bank = Session.Course.Data(AreaId.Plaza1).bank;
                    Stage.Enter(AreaId.Plaza1, bank.m, bank.u);
                    float seconds = Stage.RunUntil(() =>
                    {
                        bool banked = Session.Phase == RunPhase.Result;
                        before = banked ? before : Service.Writes;
                        return banked;
                    }, 2f);
                    Assert.That(seconds, Is.GreaterThan(0f), "he banks");
                    Assert.That(before - start, i == 1 ? Is.EqualTo(1) : Is.InRange(0, 1), "under the arch, what is new before bank " + i);
                    Assert.That(Service.Writes, Is.EqualTo(before + 1), "in the step of bank " + i);
                    Stage.Run(1.5f);
                    Assert.That(Service.Writes, Is.EqualTo(before + 1), "and not again with its panel");
                }

                Session.OpenHall("S2");
                int bought = Service.Writes;
                Session.Command(UiCommand.BuySneakers, 2);
                Assert.That(Service.Writes, Is.EqualTo(bought + 1), "with the purchase");
                yield return Settled();
                yield return OnDisk();
            }
        }

        /// <summary>
        /// An Overdrive is one write: whoever ends the app at any moment has the game before it or the game after it, never half of it. It is
        /// refused on the title screen, and the phone answers twice.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AnOverdriveIsWrittenOnceAndWhole()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Stage.Reward(Price, 1);

                // The level is there and the tier is free: only the place is wrong, and then only the level.
                yield return Open(true);
                Stage.SetLevel(GearTable.OverdriveLevel(1));
                Session.Command(UiCommand.TakeOverdrive, 0);
                Assert.That(Saved.overdrive, Is.EqualTo(0), "not on the title screen");
                Session.OpenHall("S2");
                Stage.SetLevel(GearTable.OverdriveLevel(1) - 1);
                Session.Command(UiCommand.TakeOverdrive, 0);
                Assert.That(Saved.overdrive, Is.EqualTo(0), "a level too low");
                Stage.SetLevel(GearTable.OverdriveLevel(1));
                yield return Settled();
                int writes = Service.Writes;
                int medals = Saved.medals;
                int heavy = Session.Haptics.Played(HapticPulse.Heavy);
                int light = Session.Haptics.Played(HapticPulse.Light);
                Session.Command(UiCommand.TakeOverdrive, 0);
                Assert.That(Service.Writes, Is.EqualTo(writes + 1), "one write");
                Assert.That(new[] { Saved.level, Saved.overdrive, Saved.medals }, Is.EqualTo(new[] { 0, 1, medals }));
                Assert.That(Saved.sparks, Is.EqualTo(0.0));
                Session.Command(UiCommand.TakeOverdrive, 0);
                Assert.That(Saved.overdrive, Is.EqualTo(1), "a second yes takes nothing more");
                Assert.That(Session.Haptics.Played(HapticPulse.Heavy), Is.EqualTo(heavy + 1), "the phone answers");
                Stage.Run(2f);
                Assert.That(Session.Haptics.Played(HapticPulse.Light), Is.EqualTo(light + 1), "and once more with the new factor");
                Assert.That(Session.Motion.Level, Is.EqualTo(0), "Tavi runs as fast as at level 0");
                yield return Settled();
                yield return OnDisk();
            }
        }

        /// <summary>
        /// A reset begins a new game with the old settings, only on the title screen; not even a damaged file brings the old game back.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AResetKeepsTheSettingsAndNothingElse()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Stage.Reward(Price, 2);
                Stage.SetLevel(9);
                Session.Progress.ApplySettings(data =>
                {
                    data.language = "vi";
                    data.jumpSide = 1;
                    data.vibration = false;
                    data.cameraSpeed = 1.5f;
                });
                Session.Command(UiCommand.TipSeen, 1);
                yield return Settled();
                Session.Command(UiCommand.ResetProgress, 0);
                Assert.That(Saved.level, Is.EqualTo(9), "not in the hall");

                yield return Open(true);
                Session.Command(UiCommand.ResetProgress, 0);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Home));
                var wanted = new ProgressData { language = "vi", jumpSide = 1, vibration = false, cameraSpeed = 1.5f };
                Assert.That(Differences(wanted, Saved, "after the reset"), Is.Empty);
                yield return Settled();
                yield return OnDisk();
                File.WriteAllText(Path.Combine(SaveFolder, "slot-" + ProgressService.Slot + ".json"), "{ \"damaged");
                yield return Open(true);
                Assert.That(Differences(wanted, Saved, "from the file before"), Is.Empty);
            }
        }

        /// <summary>The phone takes the app away, or ends it: what was earned since the last write is on disk.</summary>
        /// <param name="ends">The app ends; else it goes to the background.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator LeavingTheAppSaves([Values(false, true)] bool ends)
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Settled();
                Session.Command(UiCommand.RingToggle, 0);
                Assert.That(Stage.RunUntil(() => Saved.sparks > 0.0, 5f), Is.GreaterThan(0f), "the first step in the Spin Ring");
                Assert.That(Service.IsDirty, Is.True, "not written yet");
                if (ends)
                {
                    Session.SendMessage("OnApplicationQuit");
                }
                else
                {
                    Session.SendMessage("OnApplicationPause", true);
                    Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
                }

                Assert.That(Service.IsDirty, Is.False, "the write has begun");
                if (!ends)
                {
                    yield return Settled();
                }

                yield return OnDisk();
            }
        }

        /// <summary>The newest file is damaged: the game goes on with the one before it.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ADamagedFileFallsBackToTheOneBefore()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Bank();
                yield return Settled();
                Bank();
                yield return Settled();
                Assert.That(Saved.medals, Is.EqualTo(2));
                string newest = Path.Combine(SaveFolder, "slot-" + ProgressService.Slot + ".json");
                Assert.That(File.Exists(newest) && File.Exists(Path.ChangeExtension(newest, ".backup")), Is.True, "two generations");
                File.WriteAllText(newest, "{ \"damaged");
                yield return Open();
                Assert.That(Saved.medals, Is.EqualTo(1), "Medals of the file before");
                Bank();
                Assert.That(Saved.medals, Is.EqualTo(2), "he plays on");
                yield return Settled();
                Assert.That(Service.Notice, Is.EqualTo(0), "and is saved again");
                yield return OnDisk();
            }
        }

        /// <summary>
        /// A file of the version that had three zones, with three records in it, opens as it is: nothing that was earned is lost, the zones
        /// behind it begin as new ones, and only the first of them can be entered.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AGameWithThreeZonesGoesOn()
        {
            return Through(Script());

            IEnumerator Script()
            {
                var old = new ProgressData
                {
                    level = 23, sparks = 41.5, medals = 37, sneakers = 4, trails = 2, trailWorn = 1, overdrive = 1, overdriveNotice = 1, runNumber = 58,
                    hallVisits = 61, language = "vi", calmCamera = true, sound = 0.4f, tips = 0x7F,
                    zones = new[]
                    {
                        new ZoneRecord { visits = 40, cleared = true }, new ZoneRecord { visits = 22, cleared = true }, new ZoneRecord { visits = 9, cleared = true }
                    }
                };
                yield return Settled();
                using (SaveManager<ProgressData> writer = UnitySaveStorage.Create<ProgressData>(ProgressService.SchemaId, 1, SaveFolder))
                {
                    Task<SaveMetadata> write = writer.SaveAsync(ProgressService.Slot, old);
                    float limit = Time.realtimeSinceStartup + WriteSeconds;
                    while (!write.IsCompleted && Time.realtimeSinceStartup < limit)
                    {
                        yield return null;
                    }

                    Assert.That(write.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the old file is written");
                }

                yield return Open(true);
                Assert.That(Service.Notice, Is.EqualTo(0), "the file is good");
                Assert.That(old.zones.Length, Is.EqualTo(3), "the file has three records");
                ZoneRecord[] zones = old.zones;
                old.zones = new ZoneRecord[Road.ZoneCount];
                for (int i = 0; i < old.zones.Length; i++)
                {
                    old.zones[i] = i < zones.Length ? zones[i] : new ZoneRecord();
                }

                Assert.That(Differences(old, Saved, "opened"), Is.Empty);
                Session.OpenHall("S2");
                Stage.Step();
                Assert.That(Session.Course.LastZone, Is.GreaterThan(zones.Length), "this version has more zones");
                for (int i = 0; i < Road.ZoneCount; i++)
                {
                    Assert.That(Session.Hud.Zones[i].Open, Is.EqualTo(i <= zones.Length), "zone " + (i + 1) + ": the first one behind the records is open, for zone 3 was cleared");
                }

                Bank();
                yield return Settled();
                yield return OnDisk();
            }
        }

        private ProgressService Service => (ProgressService)Session.Progress;

        // Waits until everything is on disk.
        private IEnumerator Settled()
        {
            Task write = Service.FlushAsync();
            float limit = Time.realtimeSinceStartup + WriteSeconds;
            while (!write.IsCompleted && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(write.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the game is on disk");
        }

        // Reads the files as the next start of the app does, and compares them with the running game.
        private IEnumerator OnDisk()
        {
            using (SaveManager<ProgressData> reader = UnitySaveStorage.Create<ProgressData>(ProgressService.SchemaId, ProgressService.SchemaVersion, SaveFolder))
            {
                Task<SaveRecord<ProgressData>> read = reader.LoadAsync(ProgressService.Slot);
                float limit = Time.realtimeSinceStartup + WriteSeconds;
                while (!read.IsCompleted && Time.realtimeSinceStartup < limit)
                {
                    yield return null;
                }

                Assert.That(read.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the file can be read");
                Assert.That(Differences(Saved, read.Result.Data, "on disk"), Is.Empty);
            }
        }

        /// <summary>No field of the saved game is forgotten when it is copied: each has another value than in a new game.</summary>
        [Test]
        public void EveryFieldIsCopied()
        {
            var from = new ProgressData();
            int number = 3;
            Change(from, ref number);
            Assert.That(Differences(from, new ProgressData(), "new").Count, Is.EqualTo(number - 3), "every field was changed");
            var to = new ProgressData();
            ProgressService.Copy(from, to);
            Assert.That(Differences(from, to, "copied"), Is.Empty);
        }

        // Gives every field a value of its own; counts them with number.
        private static void Change(object data, ref int number)
        {
            foreach (FieldInfo field in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object value = field.GetValue(data);
                if (value is Array list)
                {
                    foreach (object entry in list)
                    {
                        Change(entry, ref number);
                    }

                    continue;
                }

                value = value is bool on ? !on
                    : value is int ? number + 10
                    : value is float ? number + 10.5f
                    : value is double ? number + 10.25
                    : value is string ? "text " + number
                    : throw new AssertionException("the test does not know the type of " + field.Name);
                field.SetValue(data, value);
                number++;
            }
        }
    }
}
