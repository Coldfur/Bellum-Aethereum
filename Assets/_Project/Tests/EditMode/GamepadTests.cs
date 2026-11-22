using Eldoria.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Eldoria.Tests
{
    /// <summary>
    /// Gamepad support: the left stick moves the pointer (GamepadCursor.Step) and the buttons are shortcuts for the game's
    /// commands (GameInput), alongside the keyboard.
    /// </summary>
    public class GamepadTests
    {
        private Gamepad pad;

        [SetUp]
        public void SetUp()
        {
            pad = InputSystem.AddDevice<Gamepad>();
            pad.MakeCurrent();
            // Edit-mode tests have no frames for "pressed this frame": a held button counts instead.
            GameInput.WasPressed = c => c.isPressed && (Gamepad.current == null || c.device == Gamepad.current);
        }

        [TearDown]
        public void TearDown()
        {
            GameInput.WasPressed = c => c.wasPressedThisFrame;
            if (pad != null) InputSystem.RemoveDevice(pad);
        }

        private void Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            InputSystem.Update();
        }

        private void Release()
        {
            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.Update();
        }

        [Test]
        public void TheStickMovesThePointerFasterTheFurtherItsPushed()
        {
            var screen = new Vector2(1920f, 1080f);
            var centre = new Vector2(960f, 540f);
            Assert.That(GamepadCursor.Step(centre, new Vector2(0.15f, 0f), 1f, screen), Is.EqualTo(centre), "inside the dead zone: no drift");
            var full = GamepadCursor.Step(centre, Vector2.right, 0.5f, screen);
            Assert.That(full.x - centre.x, Is.EqualTo(GamepadCursor.FullSpeed * 1080f * 0.5f).Within(0.01f), "full speed: screen heights per second");
            var half = GamepadCursor.Step(centre, new Vector2(0.6f, 0f), 0.5f, screen);
            Assert.That(half.x - centre.x, Is.LessThan((full.x - centre.x) / 2f), "slower than proportional near the centre, for fine aiming");
            Assert.That(GamepadCursor.Step(centre, Vector2.up, 10f, screen).y, Is.EqualTo(1079f), "stays on the screen");
        }

        [Test]
        public void TheFaceButtonsAndDpadAreTheGamesShortcuts()
        {
            (GamepadButton button, System.Func<bool> command, string name)[] map =
            {
                (GamepadButton.North, () => GameInput.NextUnit, "Y: next unit"),
                (GamepadButton.West, () => GameInput.ShootMode, "X: shoot"),
                (GamepadButton.East, () => GameInput.Cancel, "B: back out"),
                (GamepadButton.DpadUp, () => GameInput.Hold, "D-pad up: hold"),
                (GamepadButton.DpadDown, () => GameInput.Gather, "D-pad down: gather"),
                (GamepadButton.DpadRight, () => GameInput.EndMove, "D-pad right: end the move"),
                (GamepadButton.DpadLeft, () => GameInput.ResetMove, "D-pad left: reset the move"),
                (GamepadButton.Start, () => GameInput.EndTurn, "Start: end the turn"),
                (GamepadButton.Start, () => GameInput.SkipAITurn, "Start: skip the AI's turn"),
                (GamepadButton.Select, () => GameInput.Restart, "Back: restart"),
            };
            foreach (var (button, command, name) in map)
            {
                Release();
                Assert.That(command(), Is.False, $"{name}: not before it's pressed");
                Press(button);
                Assert.That(command(), Is.True, name);
            }
            Release();
        }

        [Test]
        public void ConfirmingTheEndOfTheTurnTakesStartOrDpadRight()
        {
            Press(GamepadButton.DpadRight);
            Assert.That(GameInput.ConfirmEndTurn, Is.True);
            Release();
            Press(GamepadButton.Start);
            Assert.That(GameInput.ConfirmEndTurn, Is.True);
            Assert.That(GameInput.ReadyDeployment, Is.True, "and readies deployment");
            Release();
        }
    }
}
