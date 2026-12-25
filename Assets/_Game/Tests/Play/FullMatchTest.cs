using System.Collections;
using System.Linq;
using Emberveil.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Emberveil.Play.Tests
{
    /// <summary>Plays the real scene from title to results, with a virtual touchscreen on the controls. Any logged error fails it.</summary>
    public sealed class FullMatchTest
    {
        Touchscreen _screen;
        Mouse _mouse;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        string _save;

        [SetUp]
        public void SetUp()
        {
            _save = JsonUtility.ToJson(SaveData.Current);
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            // The Editor window may not have focus while tests run.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _screen = InputSystem.AddDevice<Touchscreen>();
            // The interface drops every touch when a mouse moves, so a hand on the real mouse would fail the test.
            _mouse = Mouse.current;
            if (_mouse != null) InputSystem.DisableDevice(_mouse);
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_screen);
            if (_mouse != null) InputSystem.EnableDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            JsonUtility.FromJsonOverwrite(_save, SaveData.Current);
            SaveData.Current.Write();
            Time.timeScale = 1f;
        }

        void Touch(int id, TouchPhase phase, Vector2 at) => InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = at, pressure = 1f });

        static Vector2 At(Component c)
        {
            var rect = (RectTransform)c.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done();)
            {
                Assert.Less(Time.realtimeSinceStartup, end, "Timed out waiting for " + what);
                yield return null;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TitleToResultsWithTouch()
        {
            SceneManager.LoadScene("Arena");
            yield return null;
            var game = Object.FindAnyObjectByType<Game>();
            yield return Until(() => game.Current == Game.Screen.Title, 10f, "the title");

            game.Menus.Play();
            yield return Until(() => game.Current == Game.Screen.Select, 5f, "hero select");
            game.ChooseHero(4);
            yield return null;
            Vector3 feet = Object.FindObjectsByType<UnitView>().Single().transform.position;
            Assert.Greater(feet.y, GroundHeight.At(feet.x, feet.z), "The chosen hero stands in the floor");
            SaveData.Current.tutorialDone = true;
            game.Menus.StartMatch();
            yield return Until(() => game.Current == Game.Screen.Match, 5f, "the match");
            yield return new WaitForSecondsRealtime(1f);

            Unit player = game.Runner.Player;
            MatchSim sim = game.Runner.Sim;

            // The stick moves the hero, while a second finger holds the attack button.
            var stick = Object.FindAnyObjectByType<TouchStick>();
            Vector2 thumb = At(stick);
            Vec2 from = player.Position;
            Touch(1, TouchPhase.Began, thumb);
            yield return null; yield return null;
            Touch(1, TouchPhase.Moved, thumb + new Vector2(Screen.height * 0.12f, 0f));
            yield return null; yield return null;
            Assert.Greater(stick.Value.x, 0.9f, "Dragging right should push the stick right");
            var attack = Object.FindObjectsByType<HoldButton>().OrderByDescending(b => ((RectTransform)b.transform).rect.width).First();
            Touch(2, TouchPhase.Began, At(attack));
            yield return null; yield return null;
            Assert.IsTrue(attack.Held, "A second finger should hold the attack button");
            Assert.Greater(stick.Value.x, 0.9f, "The stick should keep working under a second finger");
            Touch(2, TouchPhase.Ended, At(attack));
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.Greater(player.Position.X - from.X, 2f, "The hero should walk right");
            Touch(1, TouchPhase.Ended, thumb);
            yield return null; yield return null;
            Assert.AreEqual(Vector2.zero, stick.Value, "Letting go should stop the hero");

            // Dragging a skill aims it; letting go casts it that way.
            var skill = Object.FindObjectsByType<SkillButton>().First(b => b.Slot == 0);
            Assert.Greater(player.AbilityRank(0), 0);
            Vector2 at = At(skill);
            Touch(3, TouchPhase.Began, at);
            yield return null; yield return null;
            Touch(3, TouchPhase.Moved, at + new Vector2(0f, Screen.height * 0.1f));
            yield return null; yield return null;
            Assert.IsTrue(skill.Active, "The skill should be aiming");
            Touch(3, TouchPhase.Ended, at + new Vector2(0f, Screen.height * 0.1f));
            yield return Until(() => player.Cooldowns[0] > 0f, 2f, "the skill to be cast");
            Assert.Greater(player.Facing.Y, 0.9f, "The skill should be cast in the dragged direction");

            // Pausing stops the clock and resuming starts it again.
            game.Hud.PausePressed();
            yield return null;
            float paused = sim.Time;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(paused, sim.Time, "Time should stand still while paused");
            game.Menus.Resume();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.Greater(sim.Time, paused);

            // Bots finish the match; the results must follow by themselves.
            for (int i = 0; i < 400 && sim.Winner < 0; i++) { game.Runner.FastForward(5f); yield return null; }
            Assert.GreaterOrEqual(sim.Winner, 0, "The match should end");
            yield return Until(() => game.Current == Game.Screen.Results, 12f, "the results");
            Assert.AreEqual(1f, Time.timeScale);

            game.Menus.PlayAgain();
            yield return Until(() => game.Current == Game.Screen.Match && game.Runner.Sim != sim, 5f, "a second match");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TutorialLeadsThroughTheFirstMatch()
        {
            SceneManager.LoadScene("Arena");
            yield return null;
            var game = Object.FindAnyObjectByType<Game>();
            yield return Until(() => game.Current == Game.Screen.Title, 10f, "the title");
            game.Menus.Play();
            yield return Until(() => game.Current == Game.Screen.Select, 5f, "hero select");
            game.ChooseHero(4);
            SaveData.Current.tutorialDone = false;
            game.Menus.StartMatch();
            yield return Until(() => game.Current == Game.Screen.Match, 5f, "the match");

            Unit player = game.Runner.Player;
            Unit rival = game.Runner.Sim.Heroes.First(h => h.Team != player.Team);
            IEnumerator Tip(string words) => Until(() => game.Hud.Announcer.CurrentTip.Contains(words), 6f, "the tip about: " + words);

            yield return Tip("drag to move");
            game.Hud.StickOverride = Vector2.right;
            yield return Tip("suggested item");
            game.Hud.StickOverride = null;
            Vector2 buy = At(game.Hud.transform.Find("Quick Buy"));
            Touch(1, TouchPhase.Began, buy);
            yield return null; yield return null;
            Touch(1, TouchPhase.Ended, buy);
            yield return Until(() => player.Items.Count == 1, 2f, "the item to be bought");

            yield return Tip("sandy path");
            player.Position = new Vec2(-30f, 3f);
            yield return Tip("Hold the large button");
            rival.Position = player.Position + new Vec2(3f, 0f);
            var attack = Object.FindObjectsByType<HoldButton>().OrderByDescending(b => ((RectTransform)b.transform).rect.width).First();
            Touch(2, TouchPhase.Began, At(attack));
            yield return Tip("Tap a skill");
            Touch(2, TouchPhase.Ended, At(attack));
            var skill = Object.FindObjectsByType<SkillButton>().First(b => b.Slot == 0);
            Touch(3, TouchPhase.Began, At(skill));
            yield return null; yield return null;
            Touch(3, TouchPhase.Ended, At(skill));
            yield return Until(() => player.Cooldowns[0] > 0f, 2f, "the skill to be cast");
            Assert.AreEqual("", game.Hud.Announcer.CurrentTip, "The last tip should leave once it was followed");

            // After the basics, reminders wait for their own moment.
            rival.Position = new Vec2(60f, 0f);
            player.Hp = player.Stats.Health * 0.2f;
            yield return Tip("Low on health");
            game.Menus.LeaveMatch();
            yield return Until(() => game.Current == Game.Screen.Title, 5f, "the title");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        [Test]
        public void DamagedSavesAreRepaired()
        {
            SaveData s = SaveData.Read("{\"quality\":9,\"frameRate\":0,\"lastHero\":-3,\"difficulty\":7,\"matches\":-2,\"wins\":5,\"music\":8.0,\"effects\":-1.0,\"cameraDistance\":3.0,\"heroMatches\":[1]}");
            Assert.AreEqual((3, 60, 0, 2), (s.quality, s.frameRate, s.lastHero, s.difficulty));
            Assert.AreEqual((0, 0), (s.matches, s.wins));
            Assert.AreEqual((1f, 0f, 1f), (s.music, s.effects, s.cameraDistance));
            Assert.AreEqual((5, 5), (s.heroMatches.Length, s.heroWins.Length));
            Assert.Catch(() => SaveData.Read("not a save"));
        }

        [Test]
        public void SettingsSurviveARestart()
        {
            string file = System.IO.Path.Combine(Application.persistentDataPath, "save.json"), temporary = file + ".tmp";
            SaveData.Current.music = 0.25f;
            SaveData.Current.difficulty = 2;
            SaveData.Current.Write();
            Restart();
            Assert.AreEqual((0.25f, 2), (SaveData.Current.music, SaveData.Current.difficulty));

            // The app was closed after writing the new file but before it replaced the old one.
            System.IO.File.Move(file, temporary);
            Restart();
            Assert.AreEqual(0.25f, SaveData.Current.music);
            System.IO.File.Delete(temporary);

            static void Restart() => typeof(SaveData).GetMethod("ResetStatics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
        }
    }
}
