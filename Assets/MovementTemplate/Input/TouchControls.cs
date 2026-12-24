using System;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Finger = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace MovementTemplate
{
    /// <summary>
    /// On-screen controls for phones and tablets: a floating stick on the left, drag to look on the right, and
    /// buttons. It only writes to <see cref="PlayerInputReader"/>, so the motor has no mobile code. The canvas is
    /// built at runtime. Set Show to Always to try it in the editor, where the mouse acts as one finger.
    /// </summary>
    [DefaultExecutionOrder(-210)]
    public class TouchControls : MonoBehaviour
    {
        public enum ShowMode { OnMobile, Always, Never }

        public enum ButtonAction { Jump, Sprint, Crouch, Interact, SwitchView, ShoulderSwap }

        [Serializable]
        public class TouchButton
        {
            public ButtonAction action;
            public string label;
            [Tooltip("Centre, measured from the bottom right corner of the safe area, in screen heights.")]
            public Vector2 fromBottomRight;
            [Tooltip("Diameter in screen heights.")] public float size = 0.15f;

            [NonSerialized] public int finger;
            [NonSerialized] public Image image;
            [NonSerialized] public Vector2 centre;
            [NonSerialized] public float radius;
        }

        [Header("References")]
        public PlayerInputReader input;
        public PlayerMotor motor;
        public CameraRig cameraRig;

        [Header("Behaviour")]
        public ShowMode show = ShowMode.OnMobile;
        [Tooltip("Degrees turned by a drag as long as the screen is high.")] public float lookDegreesPerScreen = 200f;
        [Tooltip("Pushing the stick well past its edge keeps sprinting without holding the button.")] public bool sprintLock;

        [Header("Layout")]
        [Range(0.05f, 1f)] public float opacity = 0.35f;
        [Range(0.5f, 2f)] public float scale = 1f;
        [Tooltip("Stick radius in screen heights.")] public float stickRadius = 0.13f;
        public TouchButton[] buttons =
        {
            new TouchButton { action = ButtonAction.Jump, label = "Jump", fromBottomRight = new Vector2(0.17f, 0.20f), size = 0.20f },
            new TouchButton { action = ButtonAction.Crouch, label = "Crouch", fromBottomRight = new Vector2(0.39f, 0.13f) },
            new TouchButton { action = ButtonAction.Sprint, label = "Sprint", fromBottomRight = new Vector2(0.36f, 0.34f) },
            new TouchButton { action = ButtonAction.Interact, label = "Use", fromBottomRight = new Vector2(0.14f, 0.43f) },
            new TouchButton { action = ButtonAction.SwitchView, label = "View", fromBottomRight = new Vector2(0.10f, 0.92f), size = 0.10f },
            new TouchButton { action = ButtonAction.ShoulderSwap, label = "Side", fromBottomRight = new Vector2(0.23f, 0.92f), size = 0.10f }
        };

        const int NoFinger = -1;

        GameObject canvasObject;
        Image stickBase, stickKnob;
        Sprite circle;
        Texture2D circleTexture;
        bool active, simulating;
        int stickFinger = NoFinger, lookFinger = NoFinger;
        Vector2 stickOrigin, lookLast;
        Vector2Int layoutScreen;
        Rect layoutSafeArea;

        void OnEnable()
        {
            active = input != null && (show == ShowMode.Always || (show == ShowMode.OnMobile && Application.isMobilePlatform));
            if (!active) return;

            EnhancedTouchSupport.Enable();
            if (!Application.isMobilePlatform)
            {
                TouchSimulation.Enable();
                simulating = true;
            }
            input.MouseLookEnabled = false;
            PlayerInputReader.SetCursorLocked(false);
            ReleaseAll();
            BuildCanvas();
        }

        void OnDisable()
        {
            if (!active) return;
            active = false;
            ReleaseAll();
            input.MouseLookEnabled = true;
            if (simulating) TouchSimulation.Disable();
            simulating = false;
            EnhancedTouchSupport.Disable();
            Destroy(canvasObject);
            Destroy(circle);
            Destroy(circleTexture);
        }

        void OnApplicationFocus(bool focused)
        {
            if (active && !focused) ReleaseAll();
        }

        void ReleaseAll()
        {
            stickFinger = lookFinger = NoFinger;
            foreach (TouchButton b in buttons) b.finger = NoFinger;
            input.externalMove = input.externalLookDelta = Vector2.zero;
            input.externalJump = input.externalSprint = input.externalCrouch = false;
        }

        void Update()
        {
            if (!active) return;
            if (layoutScreen.x != Screen.width || layoutScreen.y != Screen.height || layoutSafeArea != Screen.safeArea) Layout();

            foreach (TouchButton b in buttons)
            {
                bool visible = IsVisible(b.action);
                if (b.image.gameObject.activeSelf != visible) b.image.gameObject.SetActive(visible);
                if (!visible) b.finger = NoFinger;
            }

            var touches = Finger.activeTouches;
            bool stickSeen = false, lookSeen = false;
            foreach (TouchButton b in buttons)
                if (b.finger != NoFinger && !IsDown(b.finger)) b.finger = NoFinger;

            for (int i = 0; i < touches.Count; i++)
            {
                Finger touch = touches[i];
                if (touch.began) Begin(touch.touchId, touch.screenPosition);
                if (!touch.isInProgress) continue;

                if (touch.touchId == stickFinger)
                {
                    stickSeen = true;
                    MoveStick(touch.screenPosition);
                }
                else if (touch.touchId == lookFinger)
                {
                    lookSeen = true;
                    input.externalLookDelta += (touch.screenPosition - lookLast) * (lookDegreesPerScreen / Screen.height);
                    lookLast = touch.screenPosition;
                }
            }

            if (!stickSeen)
            {
                stickFinger = NoFinger;
                input.externalMove = Vector2.zero;
            }
            if (!lookSeen) lookFinger = NoFinger;

            bool jump = false, sprint = false, crouch = false;
            foreach (TouchButton b in buttons)
            {
                bool held = b.finger != NoFinger;
                SetAlpha(b.image, held ? Mathf.Min(1f, opacity * 2f) : opacity);
                if (!held) continue;
                if (b.action == ButtonAction.Jump) jump = true;
                else if (b.action == ButtonAction.Sprint) sprint = true;
                else if (b.action == ButtonAction.Crouch) crouch = true;
            }
            input.externalJump = jump;
            input.externalCrouch = crouch;
            input.externalSprint = sprint || (sprintLock && stickFinger != NoFinger && stickPush > 1.4f && input.externalMove.y > 0.7f);
            DrawStick();
        }

        float stickPush;

        static bool IsDown(int id)
        {
            var touches = Finger.activeTouches;
            for (int i = 0; i < touches.Count; i++)
                if (touches[i].touchId == id && touches[i].isInProgress) return true;
            return false;
        }

        void Begin(int id, Vector2 position)
        {
            foreach (TouchButton b in buttons)
            {
                if (!b.image.gameObject.activeSelf || (position - b.centre).magnitude > b.radius) continue;
                b.finger = id;
                switch (b.action)
                {
                    case ButtonAction.Jump: input.InjectJump(); break;
                    case ButtonAction.Interact: input.InjectInteract(); break;
                    case ButtonAction.SwitchView: input.InjectSwitchPerspective(); break;
                    case ButtonAction.ShoulderSwap: input.InjectShoulderSwap(); break;
                }
                return;
            }

            if (position.x < Screen.width * 0.45f)
            {
                if (stickFinger != NoFinger) return;
                stickFinger = id;
                stickOrigin = position;
            }
            else if (lookFinger == NoFinger)
            {
                lookFinger = id;
                lookLast = position;
            }
        }

        void MoveStick(Vector2 position)
        {
            Vector2 offset = (position - stickOrigin) / StickPixels;
            stickPush = offset.magnitude;
            input.externalMove = stickPush < 0.12f ? Vector2.zero : Vector2.ClampMagnitude(offset, 1f);
        }

        bool IsVisible(ButtonAction action)
        {
            if (action == ButtonAction.Interact) return motor == null || motor.CurrentClimb != null;
            if (action == ButtonAction.ShoulderSwap) return cameraRig != null && cameraRig.Perspective == PerspectiveMode.ThirdPerson;
            return true;
        }

        // ---------------------------------------------------------------- drawing

        float StickPixels => stickRadius * scale * Screen.height;

        void BuildCanvas()
        {
            const int size = 128;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Touch circle" };
            var pixels = new Color32[size * size];
            float middle = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float edge = middle - new Vector2(x - middle, y - middle).magnitude;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(edge) * 255f));
                }
            }
            circleTexture.SetPixels32(pixels);
            circleTexture.Apply();
            circle = Sprite.Create(circleTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));

            canvasObject = new GameObject("Touch Controls Canvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            stickBase = Circle("Stick");
            stickKnob = Circle("Stick knob");
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (TouchButton b in buttons)
            {
                b.image = Circle(b.label);
                var textObject = new GameObject("Label");
                textObject.transform.SetParent(b.image.transform, false);
                var text = textObject.AddComponent<Text>();
                text.text = b.label;
                text.font = font;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = Color.black;
                text.raycastTarget = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 8;
                text.resizeTextMaxSize = 60;
                RectTransform rect = text.rectTransform;
                rect.anchorMin = new Vector2(0.15f, 0.3f);
                rect.anchorMax = new Vector2(0.85f, 0.7f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            Layout();
        }

        Image Circle(string objectName)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(canvasObject.transform, false);
            var image = go.AddComponent<Image>();
            image.sprite = circle;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            SetAlpha(image, opacity);
            return image;
        }

        void Layout()
        {
            layoutScreen = new Vector2Int(Screen.width, Screen.height);
            layoutSafeArea = Screen.safeArea;
            foreach (TouchButton b in buttons)
            {
                b.radius = b.size * 0.5f * scale * Screen.height;
                b.centre = new Vector2(layoutSafeArea.xMax - b.fromBottomRight.x * Screen.height,
                                       layoutSafeArea.yMin + b.fromBottomRight.y * layoutSafeArea.height);
                Place(b.image, b.centre, b.radius);
            }
        }

        void DrawStick()
        {
            // At rest the stick waits in the lower left; while touched it sits under the thumb.
            bool held = stickFinger != NoFinger;
            Vector2 rest = new Vector2(layoutSafeArea.xMin + 0.24f * Screen.height, layoutSafeArea.yMin + 0.24f * Screen.height);
            Vector2 centre = held ? stickOrigin : rest;
            SetAlpha(stickBase, held ? opacity : opacity * 0.6f);
            Place(stickBase, centre, StickPixels);
            Place(stickKnob, centre + input.externalMove * StickPixels, StickPixels * 0.45f);
        }

        static void Place(Image image, Vector2 centre, float radius)
        {
            image.rectTransform.anchoredPosition = centre;
            image.rectTransform.sizeDelta = new Vector2(radius * 2f, radius * 2f);
        }

        static void SetAlpha(Image image, float alpha)
        {
            if (!Mathf.Approximately(image.color.a, alpha)) image.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
