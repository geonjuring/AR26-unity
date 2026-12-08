using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;                    // UI 위 터치인지 확인
using UnityEngine.InputSystem.EnhancedTouch;       // 여러 손가락 터치
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class GestureController : MonoBehaviour
{
    public PlaceFurniture placeFurniture;   // 조작할 가구를 알려주는 스크립트
    public int operationCount = 0;          // 조작 횟수 (실험 측정값)

    ARRaycastManager arRaycastManager;
    List<ARRaycastHit> hits = new List<ARRaycastHit>();

    bool gestureActive = false;   // 손가락이 화면에 닿아 있는 동안 true
    bool startedOnUI = false;     // 버튼 위에서 시작한 제스처면 무시
    bool changed = false;         // 이번 제스처로 가구가 움직였나
    int lastTouchCount = 0;       // 직전 프레임의 손가락 수

    Vector3 lastHitPoint;         // 한 손가락: 직전 프레임에 손가락이 가리킨 바닥 위치
    bool hasLastHit = false;
    float lastAngle;              // 두 손가락: 직전 프레임의 두 손가락 각도

    void OnEnable() { EnhancedTouchSupport.Enable(); }
    void OnDisable() { EnhancedTouchSupport.Disable(); }

    void Start()
    {
        arRaycastManager = GetComponent<ARRaycastManager>();
        if (placeFurniture == null) placeFurniture = GetComponent<PlaceFurniture>(); // 연결 빠뜨림 방지
    }

    void Update()
    {
        var touches = Touch.activeTouches;
        int count = touches.Count;

        // 제스처 시작: 손가락 0개 → 1개 이상
        if (!gestureActive && count > 0)
        {
            gestureActive = true;
            changed = false;
            startedOnUI = IsOverUI(touches[0].screenPosition);
        }

        // 제스처 끝: 손가락을 모두 뗌
        if (gestureActive && count == 0)
        {
            if (changed && !startedOnUI) operationCount++;
            gestureActive = false;
            hasLastHit = false;
            lastTouchCount = 0;
            return;
        }

        if (!gestureActive || startedOnUI) return;
        if (placeFurniture.currentFurniture == null) return;   // 놓은 가구가 없으면 무시
        Transform t = placeFurniture.currentFurniture.transform;

        if (count == 1) Drag(touches[0], t);
        else Twist(touches[0], touches[1], t);

        lastTouchCount = count;
    }

    void Drag(Touch touch, Transform t)
    {
        if (lastTouchCount != 1) hasLastHit = false;   // 손가락 수가 바뀌면 기준점 다시 잡기

        // 손가락 → 가구 높이의 무한한 바닥 평면 (판이 없는 곳을 가리켜도 계산됨)
        Ray ray = Camera.main.ScreenPointToRay(touch.screenPosition);
        Plane floor = new Plane(Vector3.up, t.position);
        if (!floor.Raycast(ray, out float dist)) return;   // 손가락이 하늘을 가리키면 무시
        Vector3 hitPoint = ray.GetPoint(dist);

        if (hasLastHit)
        {
            Vector3 delta = hitPoint - lastHitPoint;   // 이번 프레임에 손가락이 바닥에서 움직인 거리
            if (placeFurniture.MoveAsFarAsPossible(t, delta)) changed = true;   // 버튼과 같은 함수로 이동
        }
        lastHitPoint = hitPoint;
        hasLastHit = true;
    }

    void Twist(Touch a, Touch b, Transform t)
    {
        Vector2 dir = b.screenPosition - a.screenPosition;        // 두 손가락을 잇는 선
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;  // 그 선의 화면 각도

        if (lastTouchCount >= 2)   // 두 손가락이 된 첫 프레임은 기준만 잡음
        {
            float delta = Mathf.DeltaAngle(lastAngle, angle);     // 이번 프레임에 돈 각도
            if (delta != 0f && placeFurniture.TryRotate(t, -delta)) changed = true;   // 다른 가구에 파고들면 회전 안 함
        }
        lastAngle = angle;
    }

    bool IsOverUI(Vector2 screenPos)   // 이 화면 위치에 버튼, 글자가 있나
    {
        var data = new PointerEventData(EventSystem.current) { position = screenPos };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        return results.Count > 0;
    }
}