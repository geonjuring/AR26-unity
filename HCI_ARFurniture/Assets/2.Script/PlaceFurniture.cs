using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;       // Touchscreen (탭 감지)
using UnityEngine.EventSystems;      // 버튼 위 탭인지 확인
using UnityEngine.XR.ARFoundation;   // ARRaycastManager, ARRaycastHit
using UnityEngine.XR.ARSubsystems;   // TrackableType

public class PlaceFurniture : MonoBehaviour
{
    public GameObject marker;                 // Inspector에서 PlacementMarker 연결
    public GameObject[] furniturePrefabs;   // 0: 의자, 1: 테이블, 2: 소파
    public TMP_Text selectedLabel;          // "Selected: ..." 표시용
    public float wallMargin = 0.03f;        // 벽 앞에서 멈출 여유 (m). 넘어가면 올리고, 틈이 크면 내림
    int selectedIndex = 0;                  // 지금 고른 가구 번호
    [HideInInspector] public GameObject currentFurniture;   // 지금 선택된(조작할) 가구
    List<GameObject> placedFurniture = new List<GameObject>();

    ARRaycastManager arRaycastManager;
    List<ARRaycastHit> hits = new List<ARRaycastHit>();  // 결과를 담을 리스트 (재사용)
    ARAnchorManager arAnchorManager;
    ARPlane markerPlane;   // 마커가 놓인 판 (앵커를 붙일 곳)

    const float touchTolerance = 0.005f;   // 가구끼리 5mm 이하로 닿는 건 겹침으로 안 봄

    void Start()
    {
        arRaycastManager = GetComponent<ARRaycastManager>(); // 같은 오브젝트(XR Origin)에 있는 컴포넌트
        arAnchorManager = GetComponent<ARAnchorManager>();
        marker.SetActive(false);                          // 처음엔 숨김
        SelectFurniture(0);
    }

    void Update()
    {
        DetectGround();   // 매 프레임 바닥 찾기
        SelectByTap();    // 가구를 누르면 그 가구 선택
    }

    void DetectGround()
    {
        Vector2 screenCenter = new Vector2(Screen.width / 2f, Screen.height / 2f);

        if (arRaycastManager.Raycast(screenCenter, hits, TrackableType.PlaneWithinPolygon))
        {
            // 맞은 판 중 "위를 향한 수평 판"만, 그중 가장 낮은 것(바닥)을 고름
            bool found = false;
            ARRaycastHit best = default;
            foreach (ARRaycastHit h in hits)
            {
                if (!(h.trackable is ARPlane p) || p.alignment != PlaneAlignment.HorizontalUp) continue;
                if (!found || h.pose.position.y < best.pose.position.y) { best = h; found = true; }
            }

            // 판이 벽 너머로 넓어진 곳이면 (바닥보다 앞에 실제 벽이 보이면) 놓을 수 없음
            if (found && WallInFrontOf(screenCenter, best.distance)) found = false;

            marker.SetActive(found);
            if (found)
            {
                marker.transform.SetPositionAndRotation(best.pose.position, best.pose.rotation);
                markerPlane = best.trackable as ARPlane;
            }
        }
        else
        {
            marker.SetActive(false);    // 바닥이 안 잡히면 숨김 = "여기엔 못 놓음"
        }
    }

    // 화면 위치 screenPos에서, 바닥까지 거리(floorDist)보다 10cm 이상 앞에 실제 표면(벽, 구조물)이 있나?
    // 있으면 그 바닥 판 지점은 벽 너머로 잘못 넓어진 부분
    bool WallInFrontOf(Vector2 screenPos, float floorDist)
    {
        if (!arRaycastManager.Raycast(screenPos, hits, TrackableType.Depth | TrackableType.PlaneWithinPolygon)) return false;
        foreach (ARRaycastHit h in hits)
        {
            bool isWall = h.trackable is ARPlane p && p.alignment == PlaneAlignment.Vertical;
            bool isRealSurface = (h.hitType & TrackableType.Depth) != 0;
            if ((isWall || isRealSurface) && h.distance < floorDist - 0.1f) return true;
        }
        return false;
    }

    public void PlaceObject()
    {
        if (!marker.activeSelf) return; // 바닥이 안 잡혔으면 배치하지 않음

        // 마커 → 카메라 방향 (높이 차이는 무시해서 의자가 기울지 않게)
        Vector3 toCamera = Camera.main.transform.position - marker.transform.position;
        toCamera.y = 0;
        Quaternion faceCamera = Quaternion.LookRotation(toCamera);

        // 마커가 놓인 판에 앵커를 붙임 → 판이 보정되면 가구도 같이 따라감
        ARAnchor anchor = arAnchorManager.AttachAnchor(markerPlane, new Pose(marker.transform.position, Quaternion.identity));
        if (anchor == null) return;   // 앵커 생성 실패 시 배치 안 함

        // 회전 없이 생성 → 실제 크기로 콜라이더를 만든 뒤 → 카메라 쪽으로 회전 (콜라이더도 같이 돎)
        GameObject go = Instantiate(furniturePrefabs[selectedIndex], marker.transform.position, Quaternion.identity, anchor.transform);
        AddBoxCollider(go);
        go.transform.rotation = faceCamera;

        // 이미 있는 가구나 실제 벽에 파고드는 자리면 취소 (앵커째 지움, 화면에 그려지기 전에 사라짐)
        if (OverlapsAnyFurniture(go) || InsideWall(go.transform))
        {
            Debug.Log("[Place] cancel");   // 확인용, 테스트 후 삭제
            Destroy(anchor.gameObject);
            return;
        }

        placedFurniture.Add(go);
        Select(go);   // 새로 놓은 가구를 선택 (강조 포함)
    }

    // 회전 전 상태의 렌더러 크기로 가구를 꼭 맞게 감싸는 BoxCollider 추가 (물리 시뮬레이션 없이 검사용으로만 사용)
    void AddBoxCollider(GameObject go)
    {
        Bounds b = WorldBounds(go);   // 아직 회전 전이라 실제 크기 그대로
        BoxCollider c = go.AddComponent<BoxCollider>();
        Vector3 s = go.transform.lossyScale;
        c.center = go.transform.InverseTransformPoint(b.center);
        c.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
    }

    // t를 delta만큼 옮기되, 1cm씩 나눠 검사해서 막히기 직전까지만 이동 (버튼, 제스처 공용)
    // 조금이라도 움직였으면 true
    public bool MoveAsFarAsPossible(Transform t, Vector3 delta)
    {
        delta.y = 0;
        int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.01f));   // 1cm 단위 개수
        Vector3 step = delta / steps;
        bool moved = false;
        for (int i = 0; i < steps; i++)
        {
            Vector3 next = t.position + step;
            if (!CanMoveTo(t, next)) break;   // 막히면 거기서 멈춤
            t.position = next;
            moved = true;
        }
        return moved;
    }

    // t를 angle도만큼 돌리되, 다른 가구에 파고들면 돌리지 않음 (버튼, 제스처 공용). 돌렸으면 true
    public bool TryRotate(Transform t, float angle)
    {
        Quaternion next = t.rotation * Quaternion.Euler(0, angle, 0);
        if (BlockedByFurniture(t, t.position, next)) return false;
        t.rotation = next;
        return true;
    }

    // 가구 t를 next로 옮겨도 되나?
    bool CanMoveTo(Transform t, Vector3 next)
    {
        // ① 옮길 위치 아래에 판이 있어야 함
        Ray down = new Ray(next + Vector3.up * 0.5f, Vector3.down);
        if (!arRaycastManager.Raycast(down, hits, TrackableType.PlaneWithinPolygon)) return false;

        // 이동 방향
        Vector3 move = next - t.position;
        move.y = 0;
        if (move.sqrMagnitude < 0.000001f) return true;   // 거의 안 움직이면 검사 생략
        Vector3 dir = move.normalized;

        // ② 사용자(휴대폰)와 80cm보다 가까워지는 이동은 막음 (멀어지는 이동은 허용)
        Vector3 cam = Camera.main.transform.position;
        Vector3 nowFlat = t.position - cam; nowFlat.y = 0;
        Vector3 nextFlat = next - cam; nextFlat.y = 0;
        if (nextFlat.magnitude < 0.8f && nextFlat.magnitude < nowFlat.magnitude) return false;

        // ③ 다른 가구에 새로 겹치거나 더 파고드는 이동은 막음
        if (BlockedByFurniture(t, next, t.rotation)) return false;

        // ④ 이동 후 가구 상자(콜라이더, 가구와 같이 회전)의 테두리 중 이동 방향 쪽 점들이 실제 벽에 닿으면 막음
        //    점: 모서리 4개 + 변 가운데 4개 (가운데 점 = 기둥처럼 좁은 구조물용). 높이는 바닥에서 30cm
        //    ARCore 깊이 결과는 카메라(화면)에서 쏜 광선에만 오므로, 각 점을 화면 좌표로 바꿔 검사
        BoxCollider c = t.GetComponent<BoxCollider>();
        Vector3 half = Vector3.Scale(c.size, t.lossyScale) * 0.5f;              // 상자 반 크기 (m)
        Vector3 center = next + t.rotation * Vector3.Scale(c.center, t.lossyScale);   // 이동 후 상자 중심
        center.y = t.position.y + 0.3f;
        for (int sx = -1; sx <= 1; sx++)
            for (int sz = -1; sz <= 1; sz++)
            {
                if (sx == 0 && sz == 0) continue;                                       // 상자 한가운데는 제외
                Vector3 edge = t.rotation * new Vector3(sx * half.x, 0, sz * half.z);   // 중심 → 테두리 점
                if (Vector3.Dot(edge, dir) <= 0) continue;                              // 뒤쪽·옆쪽 점은 검사 안 함
                if (HitsRealSurface(center + edge)) return false;
            }
        return true;
    }

    // 가구 t가 지금 자리에서 실제 벽에 닿거나 파고들어 있나? (배치할 때 사용)
    // 상자 테두리 점 8곳(모서리 4 + 변 가운데 4)을 바닥에서 30cm 높이로 모두 검사
    bool InsideWall(Transform t)
    {
        BoxCollider c = t.GetComponent<BoxCollider>();
        Vector3 half = Vector3.Scale(c.size, t.lossyScale) * 0.5f;
        Vector3 center = t.position + t.rotation * Vector3.Scale(c.center, t.lossyScale);
        center.y = t.position.y + 0.3f;
        for (int sx = -1; sx <= 1; sx++)
            for (int sz = -1; sz <= 1; sz++)
            {
                if (sx == 0 && sz == 0) continue;
                if (HitsRealSurface(center + t.rotation * new Vector3(sx * half.x, 0, sz * half.z))) return true;
            }
        return false;
    }

    // 카메라에서 point를 볼 때, point 바로 뒤 wallMargin 이내 또는 그보다 앞에 실제 표면(벽)이 있나?
    bool HitsRealSurface(Vector3 point)
    {
        Vector3 sp = Camera.main.WorldToScreenPoint(point);
        if (sp.z <= 0) return false;   // 카메라 뒤쪽이면 검사 불가
        if (!arRaycastManager.Raycast((Vector2)sp, hits, TrackableType.Depth | TrackableType.PlaneWithinPolygon)) return false;

        float pointDist = Vector3.Distance(Camera.main.transform.position, point);
        foreach (ARRaycastHit h in hits)
        {
            bool isWall = h.trackable is ARPlane p && p.alignment == PlaneAlignment.Vertical;
            bool isRealSurface = (h.hitType & TrackableType.Depth) != 0;
            if ((isWall || isRealSurface) && h.distance < pointDist + wallMargin)   // 벽 앞 wallMargin에서 미리 멈춤
                return true;
        }
        return false;
    }

    // 가구 전체의 크기 상자 (자식 렌더러 모두 합침, 월드 축 기준) - 콜라이더 크기 잴 때 사용
    Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // 콜라이더 me를 (pos, rot)에 두었을 때 o에 파고든 깊이 (m). 안 겹치면 0
    float PenetrationDepth(BoxCollider me, Vector3 pos, Quaternion rot, BoxCollider o)
    {
        if (Physics.ComputePenetration(me, pos, rot, o, o.transform.position, o.transform.rotation, out _, out float depth))
            return depth;
        return 0f;
    }

    // 새로 놓은 go가 이미 있는 가구에 파고드나? (배치할 때 사용)
    bool OverlapsAnyFurniture(GameObject go)
    {
        BoxCollider me = go.GetComponent<BoxCollider>();
        foreach (GameObject other in placedFurniture)
            if (PenetrationDepth(me, go.transform.position, go.transform.rotation, other.GetComponent<BoxCollider>()) > touchTolerance)
                return true;
        return false;
    }

    // t를 (pos, rot)으로 바꾸면 다른 가구에 새로 겹치거나 더 파고드나? (이동, 회전 공용)
    // 이미 겹친 가구는 덜 파고드는 쪽(빼내기)만 허용
    bool BlockedByFurniture(Transform t, Vector3 pos, Quaternion rot)
    {
        BoxCollider me = t.GetComponent<BoxCollider>();
        foreach (GameObject other in placedFurniture)
        {
            if (other.transform == t) continue;
            BoxCollider o = other.GetComponent<BoxCollider>();
            float after = PenetrationDepth(me, pos, rot, o);
            if (after <= touchTolerance) continue;                                  // 안 겹침 → 통과
            if (after > PenetrationDepth(me, t.position, t.rotation, o)) return true;   // 새로 겹침 / 더 파고듦 → 막음
        }
        return false;
    }

    // 화면을 누른 순간, 손가락 광선에 닿은 가장 가까운 가구를 선택
    void SelectByTap()
    {
        var ts = Touchscreen.current;
        if (ts == null || !ts.primaryTouch.press.wasPressedThisFrame) return;   // 누른 첫 순간만
        Vector2 pos = ts.primaryTouch.position.ReadValue();
        if (IsOverUI(pos)) return;   // 버튼 누른 건 무시

        Ray ray = Camera.main.ScreenPointToRay(pos);
        GameObject nearest = null;
        float nearestDist = float.MaxValue;
        foreach (GameObject go in placedFurniture)
        {
            // 각 가구의 콜라이더에만 광선 검사 (AR 판 콜라이더에 가로막히지 않게)
            if (go.GetComponent<BoxCollider>().Raycast(ray, out RaycastHit hit, 100f) && hit.distance < nearestDist)
            {
                nearestDist = hit.distance;
                nearest = go;
            }
        }
        if (nearest != null) Select(nearest);
    }

    // 선택 바꾸기: 이전 가구는 원래 색, 새 가구는 주황색
    public void Select(GameObject go)
    {
        if (currentFurniture != null) Highlight(currentFurniture, false);
        currentFurniture = go;
        if (go != null) Highlight(go, true);
    }

    void Highlight(GameObject go, bool on)
    {
        MaterialPropertyBlock block = null;   // null = 원래 머티리얼 색으로 복귀
        if (on)
        {
            block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1f, 0.6f, 0.2f));   // URP Lit의 기본 색 속성
        }
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(block);
    }

    public void DeleteSelected()   // Delete 버튼에서 호출
    {
        if (currentFurniture == null) return;   // 선택된 가구가 없으면 무시
        placedFurniture.Remove(currentFurniture);
        Destroy(currentFurniture.transform.parent.gameObject);   // 부모 = 앵커. 앵커째 지움
        currentFurniture = null;
        if (placedFurniture.Count > 0) Select(placedFurniture[placedFurniture.Count - 1]);   // 남은 가구 중 마지막 것 선택
    }

    bool IsOverUI(Vector2 screenPos)   // GestureController와 같은 방식
    {
        var data = new PointerEventData(EventSystem.current) { position = screenPos };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        return results.Count > 0;
    }

    public void SelectFurniture(int index)   // 선택 버튼에서 호출
    {
        selectedIndex = index;
        selectedLabel.text = "Selected: " + furniturePrefabs[index].name.Replace("Furniture_", "");   // "Selected: Sofa"처럼 짧게
    }
}