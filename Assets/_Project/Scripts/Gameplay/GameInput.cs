using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Eldoria.Gameplay
{
    /// <summary>
    /// The game's commands, from the keyboard or a gamepad (whichever is pressed). The gamepad's left stick and A button
    /// drive the mouse pointer (see <see cref="GamepadCursor"/>), so everything clicked works too; these are the shortcuts.
    ///   Keyboard            Gamepad
    ///   Tab                 Y               next unit
    ///   F                   X               shoot mode
    ///   Esc                 B               back out / cancel
    ///   H / G               D-pad up / down hold / gather
    ///   Enter               D-pad right     end the move (or, deploying, ready)
    ///   Backspace           D-pad left      reset the move
    ///   N                   Start (Menu)    end the turn (and confirm it)
    ///   Space               Start (Menu)    skip the AI's turn
    ///   R                   Back (View)     restart after the battle
    /// (Camera: right stick pans, or turns and tilts after clicking it (R3); LB / RB turn, LT / RT zoom out / in: see TacticalCameraController.)
    /// </summary>
    public static class GameInput
    {
        /// <summary>Whether a button counts as pressed: pressed this frame (tests, which have no frames, can swap it).</summary>
        public static Func<ButtonControl, bool> WasPressed = c => c.wasPressedThisFrame;

        private static bool Key(Func<Keyboard, KeyControl> key) => Keyboard.current != null && WasPressed(key(Keyboard.current));
        private static bool Pad(Func<Gamepad, ButtonControl> button) => Gamepad.current != null && WasPressed(button(Gamepad.current));

        public static bool NextUnit => Key(k => k.tabKey) || Pad(p => p.buttonNorth);
        public static bool ShootMode => Key(k => k.fKey) || Pad(p => p.buttonWest);
        public static bool Cancel => Key(k => k.escapeKey) || Pad(p => p.buttonEast);
        public static bool Hold => Key(k => k.hKey) || Pad(p => p.dpad.up);
        public static bool Gather => Key(k => k.gKey) || Pad(p => p.dpad.down);
        public static bool EndMove => Key(k => k.enterKey) || Key(k => k.numpadEnterKey) || Pad(p => p.dpad.right);
        public static bool ResetMove => Key(k => k.backspaceKey) || Pad(p => p.dpad.left);
        public static bool EndTurn => Key(k => k.nKey) || Pad(p => p.startButton);
        /// <summary>"Yes, end the turn" in the confirmation box: N or Enter, or Start or D-pad right.</summary>
        public static bool ConfirmEndTurn => EndTurn || EndMove;
        public static bool SkipAITurn => Key(k => k.spaceKey) || Pad(p => p.startButton);
        public static bool Restart => Key(k => k.rKey) || Pad(p => p.selectButton);
        /// <summary>Deploying: ready (Enter, or Start or D-pad right).</summary>
        public static bool ReadyDeployment => EndMove || Pad(p => p.startButton);
    }
}
