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

        /// <summary>A prize and a purchase are written at once, each with one write.</summary>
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
                    int before = Service.Writes;
                    Bank();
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

        private static List<string> Differences(object expected, object actual, string where)
        {
            var found = new List<string>();
            foreach (FieldInfo field in expected.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object mine = field.GetValue(expected);
                object theirs = field.GetValue(actual);
                string name = where + "." + field.Name;
                if (mine is Array list && theirs is Array other && list.Length == other.Length)
                {
                    for (int i = 0; i < list.Length; i++)
                    {
                        found.AddRange(Differences(list.GetValue(i), other.GetValue(i), name + "[" + i + "]"));
                    }
                }
                else if (!Equals(mine, theirs))
                {
                    found.Add(name + ": " + mine + " and " + theirs);
                }
            }

            return found;
        }
    }
}
