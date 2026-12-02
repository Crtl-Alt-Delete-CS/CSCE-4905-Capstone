using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Lives on the TrackedCell_Parent prefab (next to ARTrackedImage).
/// Shows exactly one cell child based on which reference image was detected,
/// and hides it while the image is not being tracked.
/// Matching is by substring (case-insensitive), so "AnimalCell" and "qr_Animal" both work.
/// </summary>
[RequireComponent(typeof(ARTrackedImage))]
public class CellPrefabSwitcher : MonoBehaviour
{
    [Header("Cell Child Objects")]
    [SerializeField] private GameObject animalCell;
    [SerializeField] private GameObject bacterialCell;
    [SerializeField] private GameObject fungalCell;
    [SerializeField] private GameObject plantCell;

    [Header("QR Spawn Sizing")]
    [Tooltip("Spawned cell scale as a multiple of the tracked QR image's physical width in meters.")]
    [SerializeField] private float markerSizeMultiplier = 2.0f;
    [SerializeField] private float fallbackSpawnScale = 0.13f;
    [SerializeField] private float minSpawnScale = 0.08f;
    [SerializeField] private float maxSpawnScale = 0.20f;
    [Tooltip("Vertical lift above the QR plane as a fraction of the spawned cell scale.")]
    [SerializeField] private float verticalOffsetFactor = 0.42f;

    private ARTrackedImage trackedImage;
    private GameObject activeCell;
    private bool warnedUnmapped;
    private bool diagLogged;
    private bool hasBeenTracked;
    private bool isClaimedActive;

    private static bool warnedAboutAssets;
    private ARCellInteraction cellInteraction;

    private void Awake()
    {
        trackedImage = GetComponent<ARTrackedImage>();
        
        cellInteraction = FindFirstObjectByType<ARCellInteraction>(); 

        animalCell    = ResolveChild(animalCell,    "AnimalCell");
        bacterialCell = ResolveChild(bacterialCell, "BacterialCell");
        fungalCell    = ResolveChild(fungalCell,    "FungalCell");
        plantCell     = ResolveChild(plantCell,     "PlantCell");
    }

    /// <summary>
    /// The fields above must reference the child objects INSIDE this prefab. If they reference the
    /// prefab assets from the Project window instead, SetActive() edits the asset files themselves and
    /// never affects the spawned cell. Anything that is not a child of this object is replaced by the
    /// child with the given name.
    /// </summary>
    private GameObject ResolveChild(GameObject assigned, string childName)
    {
        if (assigned != null && assigned.scene.IsValid() && assigned.transform.IsChildOf(transform))
            return assigned;

        if (assigned != null && !warnedAboutAssets)
        {
            warnedAboutAssets = true;
            Debug.LogWarning("CellPrefabSwitcher: a cell field points at a prefab asset instead of a child of " +
                             "TrackedCell_Parent. Using the child objects by name instead; re-assign the fields to " +
                             "the children in the prefab's Hierarchy to remove this warning.", this);
        }

        Transform child = transform.Find(childName); // Find also returns inactive children
        if (child == null)
        {
            Debug.LogError($"CellPrefabSwitcher: no child named '{childName}' under '{name}'.", this);
            return null;
        }
        return child.gameObject;
    }

    private void OnEnable()
    {
        if (cellInteraction == null)
            cellInteraction = FindFirstObjectByType<ARCellInteraction>();

        if (cellInteraction != null)
        {
            cellInteraction.OnActiveCellChanged -= HandleActiveCellChanged;
            cellInteraction.OnActiveCellChanged += HandleActiveCellChanged;
        }

        // Also runs again when the ARTrackedImageManager is re-enabled (mode switch).
        activeCell = null;
        hasBeenTracked = false;
        isClaimedActive = false;
        HideAll();
        Refresh();
    }

    private void OnDisable()
    {
        if (cellInteraction != null)
            cellInteraction.OnActiveCellChanged -= HandleActiveCellChanged;

        hasBeenTracked = false;
        isClaimedActive = false;
        HideAll();
    }

    private void HandleActiveCellChanged(GameObject newActiveCell)
    {
        if (newActiveCell == activeCell)
            return;

        isClaimedActive = false;
        hasBeenTracked = false;
        if (activeCell != null && activeCell.activeSelf)
            activeCell.SetActive(false);
    }

    private void Update()
    {
        // referenceImage can be filled in after the object is spawned, so keep trying until it is.
        if (activeCell == null)
            Refresh();

        if (activeCell == null)
            return;

        TrackingState state = trackedImage.trackingState;
        if (state == TrackingState.Tracking)
        {
            if (!hasBeenTracked)
            {
                ApplySpawnTransform(activeCell);
                hasBeenTracked = true;
            }

            if (!activeCell.activeSelf)
                activeCell.SetActive(true);

            if (!isClaimedActive)
            {
                isClaimedActive = true;
                if (cellInteraction != null && cellInteraction.CurrentCell != activeCell)
                    cellInteraction.SetSpawnedObject(activeCell);
            }

            // Log once, a moment after the cell is shown, what every child looks like.
            if (!diagLogged)
            {
                diagLogged = true;
                LogDiagnostics();
            }
        }
        else if (state == TrackingState.Limited)
        {
            // Keep the active cell visible via SLAM when stepping back or tilting away from the small QR code.
            bool shouldShow = hasBeenTracked && isClaimedActive;
            if (activeCell.activeSelf != shouldShow)
                activeCell.SetActive(shouldShow);
        }
        else
        {
            hasBeenTracked = false;
            if (activeCell.activeSelf)
                activeCell.SetActive(false);

            if (isClaimedActive)
            {
                isClaimedActive = false;
                if (cellInteraction != null && cellInteraction.CurrentCell == activeCell)
                    cellInteraction.ClearSpawned();
            }
        }
    }

    private void ApplySpawnTransform(GameObject target)
    {
        float spawnScale = fallbackSpawnScale;
        if (trackedImage != null &&
            trackedImage.referenceImage.specifySize &&
            trackedImage.referenceImage.width > 0.001f)
        {
            spawnScale = Mathf.Clamp(
                trackedImage.referenceImage.width * markerSizeMultiplier,
                minSpawnScale,
                maxSpawnScale);
        }

        target.transform.localScale = Vector3.one * spawnScale;
        target.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        target.transform.localPosition = new Vector3(0f, spawnScale * verticalOffsetFactor, 0f);
    }

    private void LogDiagnostics()
    {
        string Describe(string label, GameObject go)
        {
            if (go == null) return $"  {label}: <not assigned>";
            string src = "n/a";
#if UNITY_EDITOR
            var original = UnityEditor.PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            src = original != null ? UnityEditor.AssetDatabase.GetAssetPath(original) : "(not a prefab instance)";
#endif
            return $"  {label}: object '{go.name}', activeInHierarchy={go.activeInHierarchy}, prefab asset={src}";
        }

        Debug.Log("[CellDiag] image '" + trackedImage.referenceImage.name + "'\n"
            + Describe("animalCell   ", animalCell) + "\n"
            + Describe("bacterialCell", bacterialCell) + "\n"
            + Describe("fungalCell   ", fungalCell) + "\n"
            + Describe("plantCell    ", plantCell), this);
    }

    public void UpdateVisibleCell()
    {
        activeCell = null;
        hasBeenTracked = false;
        isClaimedActive = false;
        HideAll();
        Refresh();
    }

    private void Refresh()
    {
        string imageName = trackedImage.referenceImage.name;
        if (string.IsNullOrEmpty(imageName))
            return; // not assigned yet

        string n = imageName.ToLowerInvariant();

        if (n.Contains("animal"))         activeCell = animalCell;
        else if (n.Contains("bacteria"))  activeCell = bacterialCell;
        else if (n.Contains("fungal") || n.Contains("fungi")) activeCell = fungalCell;
        else if (n.Contains("plant"))     activeCell = plantCell;

        if (activeCell != null)
        {
            Debug.Log($"CellPrefabSwitcher: image '{imageName}' mapped to '{activeCell.name}'", this);

            // Generate colliders for the organelles
            if (activeCell.GetComponent<CellOrganelleSetup>() == null)
                activeCell.AddComponent<CellOrganelleSetup>();
        }

        if (activeCell == null && !warnedUnmapped)
        {
            warnedUnmapped = true;
            Debug.LogWarning($"CellPrefabSwitcher: no cell mapped for reference image '{imageName}'.", this);
        }
    }

    private void HideAll()
    {
        if (animalCell) animalCell.SetActive(false);
        if (bacterialCell) bacterialCell.SetActive(false);
        if (fungalCell) fungalCell.SetActive(false);
        if (plantCell) plantCell.SetActive(false);
    }
}