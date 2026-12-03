using UnityEngine;
using UnityEngine.InputSystem;

namespace MultiplayerGame.Gameplay
{
    internal static class GameplayInput
    {
        public static Vector2 MoveAxes
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    float x = 0f;
                    float y = 0f;
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
                    if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
                    if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
                    return new Vector2(x, y);
                }

                float lx = 0f;
                float ly = 0f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) lx -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) lx += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ly -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ly += 1f;
                return new Vector2(lx, ly);
            }
        }

        public static Vector2 LookDelta
        {
            get
            {
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    return mouse.delta.ReadValue() * 0.05f;
                }

                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            }
        }

        public static bool FireHeld
        {
            get
            {
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    return mouse.leftButton.isPressed;
                }

                return Input.GetMouseButton(0);
            }
        }

        public static bool UpgradePressed
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    return keyboard.eKey.wasPressedThisFrame;
                }

                return Input.GetKeyDown(KeyCode.E);
            }
        }
    }
}
