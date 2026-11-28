using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Camera-free 3D cell and organelle viewer used by the Cell Library tab.
/// Reuses the cell prefabs, OrganelleSelectionManager, OrganelleInfoUI, and CellCrossSectionController
/// without activating ARSession, ARCameraManager, or ARCameraBackground.
/// </summary>
public sealed class LibraryCellViewer : MonoBehaviour
{
    public enum CellKind
    {
        Animal,
        Plant,
        Bacterial,
        Fungal
    }

    public sealed class CellMetadata
    {
        public CellKind Kind;
        public string DisplayName;
        public string ShortLabel;
        public string Classification;
        public string Summary;
    }

    private const float TapMovementThreshold = 15f;
    private const float TargetCellExtent = 0.92f;
    private const float MinZoom = 0.45f;
    private const float MaxZoom = 3.2f;
    private const float OrbitSpeedTouch = 0.28f;
    private const float OrbitSpeedMouse = 0.35f;
    private const float ScrollZoomSpeed = 0.0025f;
    private const float InfoOpenPivotY = 0.24f;
    private const float PivotLerpSpeed = 10f;

    private static readonly CellMetadata[] CatalogMetadata =
    {
        new CellMetadata
        {
            Kind = CellKind.Animal,
            DisplayName = "Animal Cell",
            ShortLabel = "Animal",
            Classification = "Eukaryotic",
            Summary = "Flexible membrane-bound cell with nucleus, mitochondria, ER, Golgi, and centrioles."
        },
        new CellMetadata
        {
            Kind = CellKind.Plant,
            DisplayName = "Plant Cell",
            ShortLabel = "Plant",
            Classification = "Eukaryotic",
            Summary = "Rigid cell wall surrounding chloroplasts, a large central vacuole, and plastids."
        },
        new CellMetadata
        {
            Kind = CellKind.Bacterial,
            DisplayName = "Bacterial Cell",
            ShortLabel = "Bacteria",
            Classification = "Prokaryotic",
            Summary = "Compact single-celled organism with nucleoid DNA, ribosomes, mesosome, and flagellum."
        },
        new CellMetadata
        {
            Kind = CellKind.Fungal,
            DisplayName = "Fungal Cell",
            ShortLabel = "Fungal",
            Classification = "Eukaryotic",
            Summary = "Walled eukaryotic cell containing a nucleus, central vacuole, mitochondria, and Golgi."
        }
    };

    private static readonly Quaternion DefaultPresentationRotation = Quaternion.Euler(-45f, 0f, 0f);
    private static readonly Vector3 StudioCameraPosition = new Vector3(0f, 0.1f, -1.65f);

    private ARCellInteraction cellInteraction;
    private CellCrossSectionController crossSectionController;
    private AppUITheme theme;
    private Camera viewerCamera;
    private ARCameraManager arCameraManager;
    private ARCameraBackground arCameraBackground;
    private TrackedPoseDriver cameraPoseDriver;

    private CameraClearFlags savedClearFlags;
    private Color savedBackgroundColor;
    private int savedCullingMask;
    private Vector3 savedCameraLocalPosition;
    private Quaternion savedCameraLocalRotation;
    private bool hasSavedCameraState;
    private readonly List<(Light light, int cullingMask)> savedLightMasks = new List<(Light, int)>();

    private GameObject pivotObject;
    private GameObject spawnedCell;
    private CellKind currentKind;
    private bool isViewerActive;
    private bool hasSelectedOrganelle;

    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private readonly List<OrganelleData> currentOrganelles = new List<OrganelleData>();

    private bool blockGestureUntilRelease;
    private bool isDragging;
    private bool suppressTap;
    private Vector2 pointerStartPos;
    private Vector2 lastMousePos;

    public bool IsViewerActive => isViewerActive;
    public CellKind CurrentKind => currentKind;
    public IReadOnlyList<OrganelleData> CurrentOrganelles => currentOrganelles;
    public float SliceAmount => crossSectionController != null ? crossSectionController.SliceAmount : 0f;

    public event Action<CellKind> OnCellChanged;
    public event Action<float> OnSliceChanged;

    public static IReadOnlyList<CellMetadata> AllCells => CatalogMetadata;

    public static CellMetadata GetMetadata(CellKind kind)
    {
        for (int i = 0; i < CatalogMetadata.Length; i++)
        {
            if (CatalogMetadata[i].Kind == kind)
                return CatalogMetadata[i];
        }

        return CatalogMetadata[0];
    }

    public void Initialize(AppUITheme appTheme)
    {
        theme = appTheme;
        ResolveSceneReferences();
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        OrganelleSelectionManager.OnOrganelleSelected += HandleOrganelleSelected;
        OrganelleSelectionManager.OnSelectionCleared += HandleSelectionCleared;

        if (crossSectionController != null)
            crossSectionController.OnSliceAmountChanged += HandleCrossSectionChanged;
    }

    private void OnDisable()
    {
        OrganelleSelectionManager.OnOrganelleSelected -= HandleOrganelleSelected;
        OrganelleSelectionManager.OnSelectionCleared -= HandleSelectionCleared;

        if (crossSectionController != null)
            crossSectionController.OnSliceAmountChanged -= HandleCrossSectionChanged;

        if (isViewerActive)
            CloseViewer();
    }

    private void Update()
    {
        if (!isViewerActive || pivotObject == null)
            return;

        UpdatePivotFraming();
        HandleInput();
    }

    private void LateUpdate()
    {
        if (!isViewerActive)
            return;

        EnforceStudioCameraAndLights();
    }

    public GameObject GetPrefab(CellKind kind)
    {
        ResolveSceneReferences();
        if (cellInteraction == null)
            return null;

        switch (kind)
        {
            case CellKind.Animal:
                return cellInteraction.AnimalCellPrefab;
            case CellKind.Plant:
                return cellInteraction.PlantCellPrefab;
            case CellKind.Bacterial:
                return cellInteraction.BacterialCellPrefab;
            case CellKind.Fungal:
                return cellInteraction.FungalCellPrefab;
            default:
                return cellInteraction.AnimalCellPrefab;
        }
    }

    public List<OrganelleData> GetPrefabOrganelles(CellKind kind)
    {
        GameObject prefab = GetPrefab(kind);
        List<OrganelleData> result = new List<OrganelleData>();
        if (prefab == null)
            return result;

        CollectUniqueOrganelles(prefab, result);
        return result;
    }

    public bool OpenCell(CellKind kind, string initialOrganelleName = null)
    {
        ResolveSceneReferences();
        GameObject prefab = GetPrefab(kind);
        if (prefab == null)
        {
            Debug.LogError($"LibraryCellViewer: prefab for {kind} is missing.", this);
            return false;
        }

        if (OrganelleSelectionManager.Instance != null)
            OrganelleSelectionManager.Instance.ClearSelection();

        if (crossSectionController != null)
            crossSectionController.ResetSlice();

        if (cellInteraction != null)
            cellInteraction.enabled = false;

        ApplyStudioCamera();
        DestroySpawnedCell();

        currentKind = kind;
        isViewerActive = true;
        hasSelectedOrganelle = false;

        if (pivotObject == null)
            pivotObject = new GameObject("LibraryCellPivot");

        pivotObject.transform.position = Vector3.zero;
        pivotObject.transform.rotation = DefaultPresentationRotation;
        pivotObject.transform.localScale = Vector3.one;

        spawnedCell = Instantiate(prefab, pivotObject.transform, false);
        spawnedCell.name = prefab.name + " (Library)";
        spawnedCell.transform.localPosition = Vector3.zero;
        spawnedCell.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        spawnedCell.transform.localScale = Vector3.one;

        if (spawnedCell.GetComponent<CellOrganelleSetup>() == null)
            spawnedCell.AddComponent<CellOrganelleSetup>();

        CenterAndNormalizeCell();
        CollectUniqueOrganelles(spawnedCell, currentOrganelles);

        if (crossSectionController != null)
            crossSectionController.BindCell(spawnedCell);

        OnCellChanged?.Invoke(currentKind);

        if (!string.IsNullOrWhiteSpace(initialOrganelleName))
            SelectOrganelleByName(initialOrganelleName);

        return true;
    }

    public void CloseViewer()
    {
        if (!isViewerActive && spawnedCell == null && pivotObject == null)
            return;

        isViewerActive = false;
        hasSelectedOrganelle = false;
        blockGestureUntilRelease = false;
        isDragging = false;
        suppressTap = false;

        if (OrganelleSelectionManager.Instance != null)
            OrganelleSelectionManager.Instance.ClearSelection();

        if (crossSectionController != null)
        {
            crossSectionController.ResetSlice();
            crossSectionController.BindCell(null);
        }

        DestroySpawnedCell();

        if (pivotObject != null)
        {
            Destroy(pivotObject);
            pivotObject = null;
        }

        currentOrganelles.Clear();
        RestoreCameraState();
    }

    public void ResetView()
    {
        if (!isViewerActive)
            return;

        blockGestureUntilRelease = true;
        isDragging = false;
        suppressTap = true;

        if (OrganelleSelectionManager.Instance != null)
            OrganelleSelectionManager.Instance.ClearSelection();

        if (crossSectionController != null)
            crossSectionController.ResetSlice();

        if (pivotObject != null)
        {
            pivotObject.transform.position = Vector3.zero;
            pivotObject.transform.rotation = DefaultPresentationRotation;
            pivotObject.transform.localScale = Vector3.one;
        }
    }

    public void SetSliceAmount(float amount)
    {
        if (!isViewerActive || crossSectionController == null)
            return;

        crossSectionController.SetSliceAmount(amount);
    }

    public void SelectOrganelle(OrganelleData data)
    {
        if (!isViewerActive || data == null || OrganelleSelectionManager.Instance == null)
            return;

        OrganelleTarget target = data.GetComponentInChildren<OrganelleTarget>(true);
        if (target == null)
            target = data.GetComponent<OrganelleTarget>();

        if (target != null)
            OrganelleSelectionManager.Instance.Select(target);
    }

    public void SelectOrganelleByName(string organelleName)
    {
        if (string.IsNullOrWhiteSpace(organelleName))
            return;

        string targetName = organelleName.Trim();
        for (int i = 0; i < currentOrganelles.Count; i++)
        {
            OrganelleData data = currentOrganelles[i];
            if (data != null && GetCleanOrganelleName(data).Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                SelectOrganelle(data);
                return;
            }
        }
    }

    public static string GetCleanOrganelleName(OrganelleData data)
    {
        if (data == null)
            return string.Empty;

        string raw = string.IsNullOrWhiteSpace(data.organelleName)
            ? data.gameObject.name
            : data.organelleName;
        return raw.Trim();
    }

    private void ResolveSceneReferences()
    {
        if (cellInteraction == null)
            cellInteraction = FindAnyObjectByType<ARCellInteraction>();

        if (crossSectionController == null)
            crossSectionController = FindAnyObjectByType<CellCrossSectionController>();

        if (crossSectionController != null)
        {
            crossSectionController.OnSliceAmountChanged -= HandleCrossSectionChanged;
            crossSectionController.OnSliceAmountChanged += HandleCrossSectionChanged;
        }

        if (viewerCamera == null)
            viewerCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();

        if (viewerCamera != null)
        {
            if (arCameraManager == null)
                arCameraManager = viewerCamera.GetComponent<ARCameraManager>();
            if (arCameraBackground == null)
                arCameraBackground = viewerCamera.GetComponent<ARCameraBackground>();
            if (cameraPoseDriver == null)
                cameraPoseDriver = viewerCamera.GetComponent<TrackedPoseDriver>();
        }
    }

    private void ApplyStudioCamera()
    {
        if (viewerCamera == null)
            return;

        if (!hasSavedCameraState)
        {
            savedClearFlags = viewerCamera.clearFlags;
            savedBackgroundColor = viewerCamera.backgroundColor;
            savedCullingMask = viewerCamera.cullingMask;
            savedCameraLocalPosition = viewerCamera.transform.localPosition;
            savedCameraLocalRotation = viewerCamera.transform.localRotation;
            hasSavedCameraState = true;

            savedLightMasks.Clear();
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].gameObject.scene == gameObject.scene)
                    savedLightMasks.Add((lights[i], lights[i].cullingMask));
            }
        }

        // Guarantee the device camera and XR pose tracking remain disabled in Library mode.
        if (arCameraManager != null)
            arCameraManager.enabled = false;
        if (arCameraBackground != null)
            arCameraBackground.enabled = false;
        if (cameraPoseDriver != null)
            cameraPoseDriver.enabled = false;

        EnforceStudioCameraAndLights();

        viewerCamera.transform.position = StudioCameraPosition;
        viewerCamera.transform.LookAt(Vector3.zero, Vector3.up);
    }

    private void EnforceStudioCameraAndLights()
    {
        int simLayer = LayerMask.NameToLayer("XR Simulation");

        if (viewerCamera != null)
        {
            if (simLayer >= 0)
                viewerCamera.cullingMask &= ~(1 << simLayer);

            viewerCamera.clearFlags = CameraClearFlags.SolidColor;
            viewerCamera.backgroundColor = theme != null
                ? theme.ARFallbackBackground
                : new Color(0.031f, 0.078f, 0.122f, 1f);
        }

        if (simLayer >= 0)
        {
            for (int i = 0; i < savedLightMasks.Count; i++)
            {
                Light sceneLight = savedLightMasks[i].light;
                if (sceneLight != null)
                    sceneLight.cullingMask &= ~(1 << simLayer);
            }
        }
    }

    private void RestoreCameraState()
    {
        if (viewerCamera == null || !hasSavedCameraState)
            return;

        viewerCamera.clearFlags = savedClearFlags;
        viewerCamera.backgroundColor = savedBackgroundColor;
        viewerCamera.cullingMask = savedCullingMask;
        viewerCamera.transform.localPosition = savedCameraLocalPosition;
        viewerCamera.transform.localRotation = savedCameraLocalRotation;

        for (int i = 0; i < savedLightMasks.Count; i++)
        {
            if (savedLightMasks[i].light != null)
                savedLightMasks[i].light.cullingMask = savedLightMasks[i].cullingMask;
        }
        savedLightMasks.Clear();

        hasSavedCameraState = false;
    }

    private void DestroySpawnedCell()
    {
        if (spawnedCell != null)
        {
            spawnedCell.SetActive(false);
            Destroy(spawnedCell);
            spawnedCell = null;
        }
    }

    private void CenterAndNormalizeCell()
    {
        if (spawnedCell == null || pivotObject == null)
            return;

        if (!TryComputeBounds(spawnedCell.transform, out Bounds bounds))
            return;

        float maxAxis = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (maxAxis > 0.0001f)
        {
            float scaleFactor = TargetCellExtent / maxAxis;
            spawnedCell.transform.localScale = Vector3.one * scaleFactor;
        }

        if (TryComputeBounds(spawnedCell.transform, out Bounds scaledBounds))
            spawnedCell.transform.position += pivotObject.transform.position - scaledBounds.center;
    }

    private static bool TryComputeBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                continue;

            string objName = r.gameObject.name;
            if (objName == "Organelle Outline" || objName.StartsWith("_"))
                continue;

            if (!hasBounds)
            {
                bounds = r.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return hasBounds;
    }

    private static void CollectUniqueOrganelles(GameObject root, List<OrganelleData> destination)
    {
        destination.Clear();
        if (root == null)
            return;

        OrganelleData[] found = root.GetComponentsInChildren<OrganelleData>(true);
        HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < found.Length; i++)
        {
            OrganelleData data = found[i];
            if (data == null)
                continue;

            string cleanName = GetCleanOrganelleName(data);
            if (string.IsNullOrEmpty(cleanName) || !seenNames.Add(cleanName))
                continue;

            destination.Add(data);
        }

        destination.Sort((a, b) => string.Compare(
            GetCleanOrganelleName(a),
            GetCleanOrganelleName(b),
            StringComparison.OrdinalIgnoreCase));
    }

    private void UpdatePivotFraming()
    {
        float targetY = hasSelectedOrganelle ? InfoOpenPivotY : 0f;
        Vector3 currentPos = pivotObject.transform.position;
        if (!Mathf.Approximately(currentPos.y, targetY))
        {
            currentPos.y = Mathf.Lerp(currentPos.y, targetY, Time.unscaledDeltaTime * PivotLerpSpeed);
            if (Mathf.Abs(currentPos.y - targetY) < 0.001f)
                currentPos.y = targetY;
            pivotObject.transform.position = currentPos;
        }
    }

    private void HandleOrganelleSelected(OrganelleTarget _)
    {
        if (isViewerActive)
            hasSelectedOrganelle = true;
    }

    private void HandleSelectionCleared()
    {
        if (isViewerActive)
            hasSelectedOrganelle = false;
    }

    private void HandleCrossSectionChanged(float value)
    {
        if (isViewerActive)
            OnSliceChanged?.Invoke(value);
    }

    private void HandleInput()
    {
        var activeTouches = Touch.activeTouches;
        bool pointerOverUI = false;

        for (int i = 0; i < activeTouches.Count; i++)
        {
            if (IsOverUI(activeTouches[i].screenPosition))
            {
                pointerOverUI = true;
                break;
            }
        }

        bool mouseHeld = Mouse.current != null &&
            (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed);

        if (activeTouches.Count == 0 && Mouse.current != null)
            pointerOverUI = IsOverUI(Mouse.current.position.ReadValue());

        if (pointerOverUI && (activeTouches.Count > 0 || mouseHeld))
            blockGestureUntilRelease = true;

        if (blockGestureUntilRelease)
        {
            isDragging = false;
            suppressTap = true;
            if (activeTouches.Count == 0 && !mouseHeld)
                blockGestureUntilRelease = false;
            return;
        }

        if (pointerOverUI)
            return;

        if (activeTouches.Count == 1)
        {
            var touch = activeTouches[0];
            if (touch.phase == TouchPhase.Began)
            {
                pointerStartPos = touch.screenPosition;
                isDragging = false;
                suppressTap = false;
            }
            else if (touch.phase == TouchPhase.Moved)
            {
                if (!isDragging && (touch.screenPosition - pointerStartPos).magnitude > TapMovementThreshold)
                    isDragging = true;

                if (isDragging)
                    OrbitCell(touch.delta, OrbitSpeedTouch);
            }
            else if (touch.phase == TouchPhase.Ended)
            {
                if (!isDragging && !suppressTap)
                    TrySelectOrganelle(touch.screenPosition);

                isDragging = false;
                suppressTap = false;
            }
        }
        else if (activeTouches.Count == 2)
        {
            var touch0 = activeTouches[0];
            var touch1 = activeTouches[1];
            suppressTap = true;
            isDragging = true;

            Vector2 prev0 = touch0.screenPosition - touch0.delta;
            Vector2 prev1 = touch1.screenPosition - touch1.delta;
            float prevDist = (prev0 - prev1).magnitude;
            float currDist = (touch0.screenPosition - touch1.screenPosition).magnitude;
            if (prevDist > 0.001f)
                ZoomByFactor(currDist / prevDist);
        }
        else if (Mouse.current != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();

            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                pointerStartPos = mousePos;
                lastMousePos = mousePos;
                isDragging = false;
                suppressTap = false;
            }
            else if (Mouse.current.leftButton.isPressed)
            {
                Vector2 delta = mousePos - lastMousePos;
                lastMousePos = mousePos;

                if (!isDragging && (mousePos - pointerStartPos).magnitude > TapMovementThreshold)
                    isDragging = true;

                if (isDragging)
                    OrbitCell(delta, OrbitSpeedMouse);
            }
            else if (Mouse.current.leftButton.wasReleasedThisFrame)
            {
                if (!isDragging && !suppressTap)
                    TrySelectOrganelle(mousePos);

                isDragging = false;
                suppressTap = false;
            }

            float scroll = Mouse.current.scroll.ReadValue().y;
            if (!Mathf.Approximately(scroll, 0f))
                ZoomByFactor(1f + scroll * ScrollZoomSpeed);
        }
    }

    private void OrbitCell(Vector2 delta, float speed)
    {
        if (pivotObject == null)
            return;

        pivotObject.transform.Rotate(Vector3.up, -delta.x * speed, Space.World);
        Vector3 rightAxis = viewerCamera != null ? viewerCamera.transform.right : Vector3.right;
        pivotObject.transform.Rotate(rightAxis, delta.y * speed, Space.World);
    }

    private void ZoomByFactor(float factor)
    {
        if (pivotObject == null || factor <= 0f)
            return;

        float nextScale = Mathf.Clamp(pivotObject.transform.localScale.x * factor, MinZoom, MaxZoom);
        pivotObject.transform.localScale = Vector3.one * nextScale;
    }

    private void TrySelectOrganelle(Vector2 screenPoint)
    {
        if (OrganelleSelectionManager.Instance == null || viewerCamera == null)
            return;

        OrganelleSelectionManager.Instance.TrySelectAtScreenPoint(screenPoint, viewerCamera);
    }

    private bool IsOverUI(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointer = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        uiHits.Clear();
        EventSystem.current.RaycastAll(pointer, uiHits);

        for (int i = 0; i < uiHits.Count; i++)
        {
            if (uiHits[i].module is GraphicRaycaster)
                return true;
        }

        return false;
    }
}
