using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class CShootingManager : MonoBehaviour
{
    private enum DragMode
    {
        None,
        Aim,
        PlaceOnRail,
    }

    private enum ContactResult
    {
        Continue,
        BlueRail,
        BounceLimit,
    }

    // 최대 충돌 횟수
    private const int MaxBounces = 10;
    private const int CupRingSegments = 40;

    [SerializeField] private Camera _viewCamera;
    [SerializeField] private MeshCollider _cupCollider;
    [SerializeField] private BoxCollider _railCollider;
    [Header("물 경계")]
    [Tooltip("물 경계")]
    [SerializeField] private BoxCollider _waterArea;

    [Min(0.01f)] [SerializeField] private float _launchSpeed = 3f;
    [Min(0.01f)] [SerializeField] private float _cupRadius = 0.12f;
    [Min(0.001f)] [SerializeField] private float _minimumDragDistance = 0.12f;

    private Transform _cup;
    private Rect _centerBounds;
    private Plane _waterPlane;
    private Plane _railPlacementPlane;
    private Vector3 _startPosition;
    private Vector2 _dragStart;
    private DragMode _dragMode;
    private LineRenderer _preview;
    private LineRenderer _dragFeedback;
    private Material _previewMaterial;
    private readonly Vector3[] _pathPoints = new Vector3[MaxBounces + 1];
    private int _pathPointCount;
    private ContactResult _pathResult;
    private int _nextPathPoint;
    private double _distanceAlongSegment;

    private void Awake()
    {
        if (_viewCamera == null || _cupCollider == null || _cupCollider.sharedMesh == null || _waterArea == null)
        {
            Debug.LogError("카메라, 컵, 물 경계 연결이 안되어있음!", this);
            enabled = false;
            return;
        }

        // 물 형태로 해둔 콜라이더 사용해서 범위 정하기
        Vector3 waterCenter = _waterArea.transform.TransformPoint(_waterArea.center);
        Vector3 waterSize = Vector3.Scale(_waterArea.size, _waterArea.transform.lossyScale);
        float halfWidth = Mathf.Abs(waterSize.x) * 0.5f - _cupRadius;
        float halfLength = Mathf.Abs(waterSize.z) * 0.5f - _cupRadius;

        if (_cupRadius <= 0f || halfWidth <= 0f || halfLength <= 0f)
        {
            Debug.LogError("컵 반지름이 이상함 -> 물이 더 커야됨!", this);
            enabled = false;
            return;
        }

        _centerBounds = Rect.MinMaxRect(waterCenter.x - halfWidth, waterCenter.z - halfLength,
            waterCenter.x + halfWidth, waterCenter.z + halfLength);
        _waterPlane = new Plane(Vector3.up, waterCenter);

        // 컵 형태 저장
        _cup = _cupCollider.transform;
        Bounds meshBounds = _cupCollider.sharedMesh.bounds;
        Vector3 parentScale = _cup.parent != null ? _cup.parent.lossyScale : Vector3.one;
        Vector3 scale = _cup.localScale;
        scale.x = 2f * _cupRadius / (meshBounds.size.x * Mathf.Abs(parentScale.x));
        scale.z = 2f * _cupRadius / (meshBounds.size.z * Mathf.Abs(parentScale.z));
        _cup.localScale = scale;

        // 컵을 수면 위치에 올리기
        Vector3 position = _cup.position;
        Vector2 startXZ = CPoolReflection.ClampPosition(_centerBounds, new Vector2(position.x, position.z));
        float bottom = _cup.TransformPoint(new Vector3(0f, meshBounds.min.y, 0f)).y;
        _startPosition = new Vector3(startXZ.x, position.y + (waterCenter.y - bottom), startXZ.y);
        SetupPreview();
        ResetCup(_startPosition);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetCup(_startPosition);
            return;
        }

        // 컵 이동중
        if (_nextPathPoint > 0)
        {
            MoveCup(_launchSpeed * Time.deltaTime);
            return;
        }

        if (Mouse.current == null)
        {
            CancelDrag();
            return;
        }

        // 드래그 상태가 없는데, 클릭한거도 아니면 빠져나가기
        if (!Mouse.current.leftButton.wasPressedThisFrame && _dragMode == DragMode.None)
        {
            return;
        }

        if (_dragMode != DragMode.None && Mouse.current.leftButton.wasReleasedThisFrame)
        {
            if (_dragMode == DragMode.Aim && _pathPointCount > 1)
            {
                // 예고로 나오는 화살표의 첫 접점으로!
                _nextPathPoint = 1;
            }
            CancelDrag();
            return;
        }

        Ray ray = _viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            BeginDrag(ray);
            return;
        }

        // 컵이랑 레일 처리 끝났으니, 이미 드래그중인 경우를 처리
        // 안눌러져있으면 초기화
        if (!Mouse.current.leftButton.isPressed)
        {
            CancelDrag();
        }
        // 레일 드래그상태면 컵 출발위치 이동
        else if (_dragMode == DragMode.PlaceOnRail)
        {
            if (_railPlacementPlane.Raycast(ray, out float distance))
            {
                MoveCupAlongRail(ray.GetPoint(distance).z);
            }
        }
        // 컵 드래그상태면 예고 경로 그리기
        else if (TryGetShotDirection(ray, out Vector2 direction))
        {
            BuildPreviewPath(direction);
        }
        // 유효하지 않은 방향이면 경로 지움
        else
        {
            _pathPointCount = 0;
            HidePreview();
        }
    }

    private void BeginDrag(Ray ray)
    {
        CancelDrag();
        Physics.SyncTransforms();
        float rayDistance = _viewCamera.farClipPlane;
        // 처음 드래그한게 컵
        if (_cupCollider.Raycast(ray, out _, rayDistance))
        {
            if (Mouse.current.leftButton.isPressed && TryProjectOnWater(ray, out _dragStart))
            {
                SetDragMode(DragMode.Aim);
            }
        }
        // 처음 드래그한게 레일
        else if (_railCollider != null && _railCollider.Raycast(ray, out RaycastHit railHit, rayDistance))
        {
            MoveCupAlongRail(railHit.point.z);
            if (Mouse.current.leftButton.isPressed)
            {
                _railPlacementPlane = new Plane(Vector3.up, railHit.point);
                SetDragMode(DragMode.PlaceOnRail);
            }
        }
    }

    private void MoveCupAlongRail(float z)
    {
        float launchZ = Mathf.Clamp(z, _centerBounds.yMin, _centerBounds.yMax);
        _cup.position = new Vector3(_startPosition.x, _startPosition.y, launchZ);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            CancelDrag();
        }
    }

    private void OnDisable()
    {
        CancelDrag();
    }

    private void OnDestroy()
    {
        if (_dragFeedback != null)
        {
            Destroy(_dragFeedback.gameObject);
        }
        if (_previewMaterial != null)
        {
            Destroy(_previewMaterial);
        }
    }

    private bool TryGetShotDirection(Ray ray, out Vector2 direction)
    {
        direction = Vector2.zero;
        if (!TryProjectOnWater(ray, out Vector2 dragEnd))
        {
            return false;
        }

        Vector2 shot = _dragStart - dragEnd;
        if (shot.sqrMagnitude < _minimumDragDistance * _minimumDragDistance)
        {
            return false;
        }

        direction = shot.normalized;
        return true;
    }

    private bool TryProjectOnWater(Ray ray, out Vector2 point)
    {
        point = default;
        if (!_waterPlane.Raycast(ray, out float distance))
        {
            return false;
        }

        Vector3 projected = ray.GetPoint(distance);
        point = new Vector2(projected.x, projected.z);
        return true;
    }

    private void MoveCup(float distance)
    {
        double remainingDistance = distance;
        while (_nextPathPoint < _pathPointCount)
        {
            Vector3 start = _pathPoints[_nextPathPoint - 1];
            Vector3 end = _pathPoints[_nextPathPoint];
            double segmentLength = Vector3.Distance(start, end);
            double distanceToEnd = segmentLength - _distanceAlongSegment;
            if (remainingDistance < distanceToEnd)
            {
                _distanceAlongSegment += remainingDistance;
                _cup.position = Vector3.Lerp(start, end, (float)(_distanceAlongSegment / segmentLength));
                return;
            }

            _cup.position = end;
            remainingDistance -= distanceToEnd;
            _distanceAlongSegment = 0d;
            _nextPathPoint++;
        }

        if (_pathResult == ContactResult.BounceLimit)
        {
            ResetCup(_pathPoints[0]);
        }
        else
        {
            ClearPath();
        }
    }

    private static ContactResult ResolveContact(CPoolReflection.Wall contact, ref Vector2 direction, ref int bounces)
    {
        // X가 가장 작은 벽 -> 출발위치
        // 나중에 사양 바뀌면 수정할 것
        if ((contact & CPoolReflection.Wall.MinX) != 0) return ContactResult.BlueRail;
        bounces++;
        if (bounces >= MaxBounces) return ContactResult.BounceLimit;

        direction = CPoolReflection.Reflect(direction, contact);
        return ContactResult.Continue;
    }

    private void SetupPreview()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("조준 경로를 그릴 대상이 없음 (셰이더 필요)", this);
            return;
        }

        _previewMaterial = new Material(shader) { renderQueue = 3100 };
        _preview = CreateLine(gameObject);
        _preview.widthMultiplier = 0.035f;
        _preview.startColor = _preview.endColor = new Color(1f, 0.89f, 0.46f);

        var feedbackObject = new GameObject("Drag Feedback");
        feedbackObject.transform.SetParent(transform, false);
        feedbackObject.layer = gameObject.layer;
        _dragFeedback = CreateLine(feedbackObject);
    }

    private LineRenderer CreateLine(GameObject owner)
    {
        LineRenderer line = owner.AddComponent<LineRenderer>();
        line.sharedMaterial = _previewMaterial;
        line.useWorldSpace = true;
        line.numCornerVertices = 2;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.positionCount = 0;
        return line;
    }

    private void SetDragMode(DragMode mode)
    {
        _dragMode = mode;
        if (_dragFeedback == null) return;

        switch (mode)
        {
            case DragMode.Aim:
                ShowCupRing();
                break;
            case DragMode.PlaceOnRail:
                ShowRailHighlight();
                break;
            default:
                _dragFeedback.positionCount = 0;
                break;
        }
    }

    // 일단은 테스트용이니까 라인렌더러 재활용하기
    private void ShowCupRing()
    {
        Vector3 center = _cup.position;
        center.y = _cupCollider.bounds.min.y + 0.025f;
        float radius = _cupRadius + 0.075f;
        _dragFeedback.loop = true;
        _dragFeedback.widthMultiplier = 0.045f;
        _dragFeedback.startColor = _dragFeedback.endColor = new Color(1f, 0.82f, 0.24f);
        _dragFeedback.positionCount = CupRingSegments;
        for (int i = 0; i < CupRingSegments; i++)
        {
            float angle = 2f * Mathf.PI * i / CupRingSegments;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            _dragFeedback.SetPosition(i, center + offset);
        }
    }

    private void ShowRailHighlight()
    {
        Bounds rail = _railCollider.bounds;
        float y = rail.max.y + 0.015f;
        _dragFeedback.loop = false;
        _dragFeedback.widthMultiplier = 0.075f;
        _dragFeedback.startColor = _dragFeedback.endColor = new Color(0.25f, 0.94f, 1f);
        _dragFeedback.positionCount = 2;
        _dragFeedback.SetPosition(0, new Vector3(rail.center.x, y, rail.min.z));
        _dragFeedback.SetPosition(1, new Vector3(rail.center.x, y, rail.max.z));
    }

    private void BuildPreviewPath(Vector2 direction)
    {
        Vector3 cupPosition = _cup.position;
        Vector2 position = new Vector2(cupPosition.x, cupPosition.z);
        int bounces = 0;
        _pathPointCount = 1;
        _pathResult = ContactResult.Continue;
        _pathPoints[0] = cupPosition;
        while (_pathPointCount < _pathPoints.Length)
        {
            double distance = double.PositiveInfinity;
            CPoolReflection.Wall contact = CPoolReflection.AdvanceToContact(_centerBounds, ref position, direction, ref distance);
            if (contact == CPoolReflection.Wall.None) break;

            _pathPoints[_pathPointCount++] = new Vector3(position.x, cupPosition.y, position.y);
            _pathResult = ResolveContact(contact, ref direction, ref bounces);
            if (_pathResult != ContactResult.Continue) break;
        }

        if (_pathResult == ContactResult.Continue) _pathPointCount = 0;
        if (_preview == null) return;

        _preview.positionCount = _pathPointCount;
        for (int i = 0; i < _pathPointCount; i++)
        {
            _preview.SetPosition(i, _pathPoints[i]);
        }
    }

    private void HidePreview()
    {
        if (_preview != null)
        {
            _preview.positionCount = 0;
        }
    }

    private void CancelDrag()
    {
        SetDragMode(DragMode.None);
        if (_nextPathPoint == 0) _pathPointCount = 0;
        HidePreview();
    }

    private void ClearPath()
    {
        _pathPointCount = 0;
        _nextPathPoint = 0;
        _distanceAlongSegment = 0d;
    }

    private void ResetCup(Vector3 position)
    {
        ClearPath();
        CancelDrag();
        _cup.position = position;
    }
}
