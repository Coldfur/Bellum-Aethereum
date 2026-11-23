using System.Collections;
using System.Linq;
using System.Reflection;
using Eldoria.CameraControl;
using Eldoria.Gameplay;
using Eldoria.Rules;
using Eldoria.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    /// <summary>
    /// A play-test of the Sphinxian Distruptrix's Psionic Warp in a live battle, driven by real mouse clicks through the
    /// battle controller: pick a unit, then a spot (an occupied spot is refused with the error sound), Esc backs out of a
    /// half-chosen warp, her own unit can be warped, and the battle carries on afterwards (the enemy's turn, the warped
    /// friendly unit moving from where it landed).
    /// </summary>
    public class PsionicWarpPlayTests
    {
        private Mouse mouse;
        private Camera cam;
        private MovementController controller;
        private Unit distruptrix, friends, enemy;
        private InputSettings.BackgroundBehavior oldBackground;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
#endif

        private static UnitTemplate Real(string file)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<UnitTemplate>($"Assets/_Project/Data/Units/{file}.asset");
#else
            return null;
#endif
        }

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            void Place(Scene loaded, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= Place;
                var root = new GameObject("Armies").transform;
                distruptrix = ArmyDeployment.Spawn(Real("SphinxianDistruptrix"), Side.Player, new Vector3(8f, 0f, -16f), Quaternion.identity, "Sphinxian Distruptrix", root);
                friends = ArmyDeployment.Spawn(TestArmies.InfantrySquad, Side.Player, new Vector3(0f, 0f, -16f), Quaternion.identity, "Infantry Squad", root);
                enemy = ArmyDeployment.Spawn(TestArmies.InfantrySquad, Side.AI, new Vector3(8f, 0f, -4f), Quaternion.Euler(0f, 180f, 0f), "Infantry Squad (Enemy)", root);
            }
            SceneManager.sceneLoaded += Place;
            SceneManager.LoadScene("CubeRoom");
            yield return null;
            yield return null;
            oldBackground = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            // The editor only passes input to the game while the Game view has focus; a test runs without one.
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            controller = Object.FindFirstObjectByType<MovementController>();
            cam = Camera.main;
            // A fixed view straight down over the fight, so every click lands where it's aimed.
            foreach (var c in Object.FindObjectsByType<TacticalCameraController>(FindObjectsSortMode.None)) c.enabled = false;
            // The HUD panel covers the left of the screen (420 px), so the fight is framed in the strip to its right.
            const float height = 90f;
            float metresPerPixel = 2f * height * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            float stripCentre = (440f + Screen.width) * 0.5f;
            float camX = 7.5f - (stripCentre - Screen.width * 0.5f) * metresPerPixel;
            cam.transform.SetPositionAndRotation(new Vector3(camX, height, -14f), Quaternion.Euler(90f, 0f, 0f));
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
#endif
        }

        private string Message => (string)typeof(MovementController).GetField("message", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
        private Unit WarpUnit => (Unit)typeof(MovementController).GetField("warpUnit", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);

        /// <summary>Moves the mouse over a world point, then clicks it (press one frame, release the next).</summary>
        private IEnumerator ClickAt(Vector3 world)
        {
            Vector2 screen = cam.WorldToScreenPoint(world);
            Assert.That(screen.x, Is.GreaterThan(440f).And.LessThan(Screen.width), $"{world} is framed clear of the HUD");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null;
        }

        private IEnumerator PressEsc()
        {
            var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Escape));
            yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
        }

        private static Vector3 Chest(Soldier s) => s.Position + Vector3.up * s.Height * 0.6f;

        [UnityTest]
        public IEnumerator WarpIsPlayedWithTwoClicksAndTheBattleCarriesOn()
        {
            var d = distruptrix.Leader;
            var warp = d.Abilities.Single(a => a.displayName == "Psionic Warp");
            Assert.That(controller.SelectUnit(distruptrix), Is.True);
            controller.BeginAbility(d, warp);   // the HUD button
            Assert.That(controller.TargetingAbility, Is.EqualTo(warp));

            // Clicking bare ground first only asks for a unit.
            yield return ClickAt(new Vector3(16f, 0f, -16f));
            Assert.That(Message, Does.StartWith("Click a unit for Psionic Warp"), Message);
            Assert.That(WarpUnit, Is.Null);

            // Click an enemy soldier: that unit is chosen, and the prompt asks where to.
            yield return ClickAt(Chest(enemy.LivingSoldiers.Last()));
            Assert.That(WarpUnit, Is.EqualTo(enemy), Message);
            Assert.That(Message, Does.StartWith("Now click where to move Infantry Squad (Enemy)"));

            // Onto the friendly squad: refused with the error sound; still choosing a spot.
            int errors = CombatAudio.ErrorSoundsPlayed;
            var before = enemy.LivingSoldiers.Select(s => s.Position).ToList();
            yield return ClickAt(friends.Leader.Position);
            Assert.That(CombatAudio.ErrorSoundsPlayed, Is.EqualTo(errors + 1), "error sound");
            Assert.That(Message, Does.Contain("occupied"), Message);
            Assert.That(enemy.LivingSoldiers.Select(s => s.Position), Is.EqualTo(before), "nothing moved");
            Assert.That(controller.HasTakenAction, Is.False);
            Assert.That(WarpUnit, Is.EqualTo(enemy), "still waiting for a spot");

            // Past the south wall (the room is 60 x 44 m): said plainly.
            Assert.That(ActiveAbilities.WhyCannotUse(d, warp, targetUnit: enemy, targetPoint: new Vector3(16f, 0f, -24f)),
                Is.EqualTo("Not a valid location: outside the battlefield"));

            // A clear spot to the east (the room is 60 x 44 m): the whole squad lands there, formation kept, and her turn is over.
            var spot = new Vector3(16f, 0f, -12f);
            var shift = spot - enemy.Leader.Position; shift.y = 0f;
            yield return ClickAt(spot);
            Assert.That(controller.HasTakenAction, Is.True, Message);
            Assert.That(Measure.Horizontal(enemy.Leader.Position, spot), Is.LessThan(0.3f), "the leader where clicked");
            var after = enemy.LivingSoldiers.Select(s => s.Position).ToList();
            for (int i = 0; i < before.Count; i++)
                Assert.That(Measure.Horizontal(after[i], before[i] + shift), Is.LessThan(0.01f), "formation kept");
            Assert.That(Message, Does.Contain("uses Psionic Warp"));
            Debug.Log($"[Warp play-test] after the warp: {Message}");

            // The enemy's turn plays out from where it was put (no errors), then it's the player's turn again.
            int turn = Turns.Current;
            controller.EndTurn(instant: true);
            for (int i = 0; i < 600 && controller.IsAITurn; i++) yield return null;
            Assert.That(controller.IsAITurn, Is.False, "back to the player");
            Assert.That(Turns.Current, Is.EqualTo(turn + 1));
            Debug.Log($"[Warp play-test] the enemy acted: leader now at {enemy.Leader?.Position}; Distruptrix health {d.Health}, alive {d.IsAlive}; friends {friends.LivingSoldiers.Count()} standing");
        }

        [UnityTest]
        public IEnumerator EscBacksOutAndHerOwnSideCanBeWarpedThenMove()
        {
            var d = distruptrix.Leader;
            var warp = d.Abilities.Single(a => a.displayName == "Psionic Warp");

            // Esc backs out of a half-chosen warp.
            Assert.That(controller.SelectUnit(distruptrix), Is.True);
            controller.BeginAbility(d, warp);
            yield return ClickAt(Chest(friends.Leader));
            Assert.That(WarpUnit, Is.EqualTo(friends));
            yield return PressEsc();
            Assert.That(controller.TargetingAbility, Is.Null);
            Assert.That(WarpUnit, Is.Null);

            // Her own squadmates are warped forward, then still get their own move this turn.
            controller.BeginAbility(d, warp);
            yield return ClickAt(Chest(friends.Leader));
            var forward = friends.Leader.Position + new Vector3(-6f, 0f, 0f);
            yield return ClickAt(forward);
            Assert.That(controller.HasTakenAction, Is.True, Message);
            Assert.That(Measure.Horizontal(friends.Leader.Position, forward), Is.LessThan(0.3f));
            Assert.That(controller.HasActed(friends), Is.False, "the warped unit hasn't acted");
            Assert.That(controller.SelectUnit(friends), Is.True, "and can be ordered now");
            var start = friends.Leader.Position;
            Assert.That(controller.OrderLeaderMove(start + new Vector3(-4f, 0f, 2f)), Is.True, "it moves from where it landed");
        }
    }
}
