using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
[RequireComponent(typeof(ARPlaneManager))]
public class FloorOnlyPlaneFilter : MonoBehaviour
{
    [Header("Geometry")]
    [Tooltip("How parallel to world-up the plane normal must be (1 = perfectly horizontal).")]
    [SerializeField, Range(0.9f, 1f)] float normalDot = 0.97f;
    [Header("Floor Lock")]
    [Tooltip("Min plane area (m²) to qualify as floor candidate during lock phase.")]
    [SerializeField] float minLockArea = 1.0f;
    [Tooltip("Plane must persist this long before its Y is locked as floor.")]
    [SerializeField] float lockHysteresis = 1.0f;
    [Tooltip("Floor candidate must be at least this far below the camera.")]
    [SerializeField] float minCameraToFloor = 0.8f;
    [Header("Acceptance Band")]
    [Tooltip("After lock, accept any horizontal-up plane within ±this Y distance.")]
    [SerializeField] float yTolerance = 0.10f;
    ARPlaneManager planeManager;
    Camera arCamera;
    bool floorLocked;
    float lockedFloorY;
    float candidateY = float.NaN;
    float candidateSince;
    void Awake()
    {
        planeManager = GetComponent<ARPlaneManager>();
        planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        arCamera = Camera.main;
    }
    void OnEnable()  => planeManager.planesChanged += OnPlanesChanged;
    void OnDisable() => planeManager.planesChanged -= OnPlanesChanged;
    void OnPlanesChanged(ARPlanesChangedEventArgs e)
    {
        if (!floorLocked) TryLockFloor();
        foreach (var p in e.added)   ApplyFilter(p);
        foreach (var p in e.updated) ApplyFilter(p);
        // 'removed' planes are handled by AR Foundation; nothing to do.
    }
    void TryLockFloor()
    {
        ARPlane lowest = null;
        float lowestY = float.MaxValue;
        foreach (var p in planeManager.trackables)
        {
            if (!IsHorizontalUp(p)) continue;
            if (p.trackingState != TrackingState.Tracking) continue;
            if (Area(p) < minLockArea * 0.5f) continue; // soft pre-filter

            if (p.center.y < lowestY)
            {
                lowestY = p.center.y;
                lowest = p;
            }
        }
        if (lowest == null) return;
        if (arCamera.transform.position.y - lowestY < minCameraToFloor) return;
        // Hysteresis: candidate Y must remain stable for lockHysteresis seconds
        if (float.IsNaN(candidateY) || Mathf.Abs(lowestY - candidateY) > yTolerance)
        {
            candidateY = lowestY;
            candidateSince = Time.time;
            return;
        }
        if (Time.time - candidateSince >= lockHysteresis && Area(lowest) >= minLockArea)
        {
            lockedFloorY = candidateY;
            floorLocked  = true;
            Debug.Log($"[FloorFilter] Floor locked at Y={lockedFloorY:F3}");
            // Re-evaluate every existing plane against the new lock.
            foreach (var p in planeManager.trackables) ApplyFilter(p);
        }
    }
    void ApplyFilter(ARPlane plane)
    {
        bool keep = false;

        if (IsHorizontalUp(plane))
        {
            // Hard rejects regardless of Y — clutter that the classifier *did* recognize.
            var c = plane.classification;
            bool nonFloorClass =
                c == PlaneClassification.Table ||
                c == PlaneClassification.Seat  ||
                c == PlaneClassification.Wall  ||
                c == PlaneClassification.Ceiling;

            if (!nonFloorClass)
            {
                if (floorLocked)
                    keep = Mathf.Abs(plane.center.y - lockedFloorY) <= yTolerance;
                else
                    keep = false; // hide everything until lock — prevents flicker on tables
            }
        }

        SetPlaneVisible(plane, keep);
    }
    bool IsHorizontalUp(ARPlane p) =>
        p.alignment == PlaneAlignment.HorizontalUp &&
        Vector3.Dot(p.normal, Vector3.up) >= normalDot;

    static float Area(ARPlane p) => p.size.x * p.size.y;

    static void SetPlaneVisible(ARPlane plane, bool visible)
    {
        // Don't disable the GameObject — that stops AR Foundation from updating it.
        // Just hide its renderers/colliders so tracking and subsumption keep working.
        var mr = plane.GetComponent<MeshRenderer>();
        if (mr) mr.enabled = visible;
        var lr = plane.GetComponent<LineRenderer>();
        if (lr) lr.enabled = visible;
        var mc = plane.GetComponent<MeshCollider>();
        if (mc) mc.enabled = visible;
    }
}