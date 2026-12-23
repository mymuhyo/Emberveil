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
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_screen);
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
    }
}
