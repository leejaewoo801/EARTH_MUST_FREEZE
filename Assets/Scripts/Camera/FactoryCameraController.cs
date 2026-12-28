using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class FactoryCameraController : MonoBehaviour
{
    [SerializeField]
    private Camera mainCamera;

    [Header("Movement")]
    [SerializeField]
    private float moveSpeed = 12f;

    [SerializeField]
    private float dragThreshold = 6f;

    [SerializeField, Min(0.1f)]
    private float focusDuration = 0.5f;

    [Header("Rotation")]
    [SerializeField]
    private float rotateSpeed = 0.2f;

    [SerializeField]
    private float pitch = 50f;

    [SerializeField]
    private float minPitch = 25f;

    [SerializeField]
    private float maxPitch = 80f;

    [Header("Zoom")]
    [SerializeField]
    private float distance = 20f;

    [SerializeField]
    private float zoomSpeed = 0.2f;

    [SerializeField]
    private float minDistance = 5f;

    [SerializeField]
    private float maxDistance = 60f;


    private BuildingPlacementManager placementManager;
    private float yaw;

    private Vector2 rightClickStart;

    private bool rightDragging;
    private Vector3 focusStart;
    private Vector3 focusTarget;
    private float focusProgress = 1f;


    public bool WasShortRightClickThisFrame
    {
        get;
        private set;
    }


    private void Awake()
    {
        placementManager = FindAnyObjectByType<BuildingPlacementManager>();
        if (mainCamera == null)
        {
            mainCamera =
                GetComponentInChildren<Camera>();
        }

        pitch =
            Mathf.Clamp(
                pitch,
                minPitch,
                maxPitch);

        distance =
            Mathf.Clamp(
                distance,
                minDistance,
                maxDistance);

        ApplyCameraTransform();
    }


    private void Update()
    {
        WasShortRightClickThisFrame =
            false;

        if (placementManager != null && placementManager.UIBlocksInput) { rightDragging = false; return; }

        HandleKeyboardMovement();
        HandleRightMouseDrag();
        UpdateFocus();
        HandleRotation();
        HandleZoom();

        ApplyCameraTransform();
    }


    internal void SaveCamera(RegionState state)
    {
        state.CameraPosition = transform.position;
        state.CameraAngles = new Vector2(pitch, yaw);
        state.Zoom = distance;
    }

    internal void RestoreCamera(RegionState state)
    {
        focusProgress = 1;
        rightDragging = WasShortRightClickThisFrame = false;
        transform.position = state.CameraPosition;
        pitch = Mathf.Clamp(state.CameraAngles.x, minPitch, maxPitch);
        yaw = state.CameraAngles.y;
        distance = Mathf.Clamp(state.Zoom, minDistance, maxDistance);
        ApplyCameraTransform();
    }

    public void FocusOn(Vector3 worldPosition)
    {
        focusStart = transform.position;
        focusTarget = worldPosition;
        focusProgress = 0f;
    }

    private void UpdateFocus()
    {
        if (focusProgress >= 1f) return;
        focusProgress = Mathf.Min(1f, focusProgress + Time.unscaledDeltaTime / focusDuration);
        // 남은 거리를 남은 시간의 세제곱에 비례시켜 목표 지점에서 속도가 0이 되도록 한다.
        float remaining = 1f - focusProgress;
        transform.position = Vector3.Lerp(focusTarget, focusStart, remaining * remaining * remaining);
    }

    private void HandleKeyboardMovement()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        Vector3 input =
            Vector3.zero;

        if (Keyboard.current.wKey.isPressed)
            input.z += 1f;

        if (Keyboard.current.sKey.isPressed)
            input.z -= 1f;

        if (Keyboard.current.dKey.isPressed)
            input.x += 1f;

        if (Keyboard.current.aKey.isPressed)
            input.x -= 1f;

        if (input == Vector3.zero) return;
        focusProgress = 1f;

        input =
            Vector3.ClampMagnitude(
                input,
                1f);

        Quaternion yawRotation =
            Quaternion.Euler(
                0f,
                yaw,
                0f);

        Vector3 movement =
            yawRotation *
            new Vector3(
                input.x,
                0f,
                input.z);

        transform.position +=
            movement *
            moveSpeed *
            Time.unscaledDeltaTime;
    }


    private void HandleRightMouseDrag()
    {
        if (Mouse.current == null)
        {
            return;
        }

        if (Mouse.current.rightButton
            .wasPressedThisFrame)
        {
            rightClickStart =
                Mouse.current.position
                    .ReadValue();

            rightDragging = false;
        }

        if (Mouse.current.rightButton
            .isPressed)
        {
            Vector2 current =
                Mouse.current.position
                    .ReadValue();

            if (!rightDragging &&
                Vector2.Distance(
                    current,
                    rightClickStart) >
                dragThreshold)
            {
                rightDragging = true;
            }

            if (rightDragging)
            {
                focusProgress = 1f;
                Vector2 delta =
                    Mouse.current.delta
                        .ReadValue();

                PanCamera(delta);
            }
        }

        if (Mouse.current.rightButton
            .wasReleasedThisFrame)
        {
            if (!rightDragging)
            {
                WasShortRightClickThisFrame =
                    true;
            }

            rightDragging = false;
        }
    }


    private void PanCamera(Vector2 delta)
    {
        if (mainCamera == null)
        {
            return;
        }

        float worldPerPixel =
            2f *
            distance *
            Mathf.Tan(
                mainCamera.fieldOfView *
                0.5f *
                Mathf.Deg2Rad) /
            Mathf.Max(
                1f,
                Screen.height);

        Quaternion yawRotation =
            Quaternion.Euler(
                0f,
                yaw,
                0f);

        Vector3 right =
            yawRotation *
            Vector3.right;

        Vector3 forward =
            yawRotation *
            Vector3.forward;

        transform.position +=
            (-right * delta.x -
             forward * delta.y) *
            worldPerPixel;
    }


    private void HandleRotation()
    {
        if (Mouse.current == null ||
            !Mouse.current.middleButton
                .isPressed)
        {
            return;
        }

        Vector2 delta =
            Mouse.current.delta
                .ReadValue();

        yaw +=
            delta.x *
            rotateSpeed;

        pitch -=
            delta.y *
            rotateSpeed;

        pitch =
            Mathf.Clamp(
                pitch,
                minPitch,
                maxPitch);
    }


    private void HandleZoom()
    {
        if (Mouse.current == null)
        {
            return;
        }

        float scroll =
            Mouse.current.scroll
                .ReadValue().y;

        if (Mathf.Approximately(
                scroll,
                0f))
        {
            return;
        }

        float zoomFactor =
            Mathf.Exp(
                -scroll /
                120f *
                zoomSpeed);

        distance *= zoomFactor;

        distance =
            Mathf.Clamp(
                distance,
                minDistance,
                maxDistance);
    }


    private void ApplyCameraTransform()
    {
        transform.rotation =
            Quaternion.Euler(
                0f,
                yaw,
                0f);

        Quaternion localRotation =
            Quaternion.Euler(
                pitch,
                0f,
                0f);

        mainCamera.transform.localRotation =
            localRotation;

        mainCamera.transform.localPosition =
            localRotation *
            Vector3.back *
            distance;
    }
}
