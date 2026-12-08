using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ButtonController : MonoBehaviour
{
    public PlaceFurniture placeFurniture;   // 조작할 가구를 알려주는 스크립트
    public float moveStep = 0.05f;          // 한 번에 이동 거리 (m) = 5cm
    public float rotateStep = 15f;          // 한 번에 회전 각도 (도)
    public int operationCount = 0;          // 조작 횟수 (실험 측정값)

    ARRaycastManager arRaycastManager;
    List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Start()
    {
        arRaycastManager = GetComponent<ARRaycastManager>();   // 같은 XR Origin에 있음
    }

    Transform Target()   // 지금 조작할 가구 (없으면 null)
    {
        if (placeFurniture.currentFurniture == null) return null;
        return placeFurniture.currentFurniture.transform;
    }

    void Move(float forward, float right)
    {
        Transform t = Target();
        if (t == null) return;              // 놓은 가구가 없으면 무시

        // 사용자(휴대폰) 위치 → 가구 위치 = "앞". 카메라 '방향'은 쓰지 않음
        Vector3 fwd = t.position - Camera.main.transform.position;
        fwd.y = 0;
        if (fwd.sqrMagnitude < 0.0001f)     // 가구 바로 위에 서 있는 특수한 경우
        {
            fwd = Camera.main.transform.forward;
            fwd.y = 0;
        }
        fwd.Normalize();
        Vector3 rightDir = Vector3.Cross(Vector3.up, fwd);   // 바닥 위에서 fwd의 정확히 오른쪽

        operationCount++;                   // 누른 것 자체가 조작 (막혀도 셈)

        // 5cm 이동, 막히면 막히기 직전까지 (제스처와 같은 함수)
        placeFurniture.MoveAsFarAsPossible(t, (fwd * forward + rightDir * right) * moveStep);
    }

    // 버튼에 연결된 함수들 (이름이 같아서 OnClick 다시 연결 안 해도 됨)
    public void MoveForward() { Move(1, 0); }
    public void MoveBack() { Move(-1, 0); }
    public void MoveLeft() { Move(0, -1); }
    public void MoveRight() { Move(0, 1); }

    public void Rotate(int sign)   // 1: 시계 방향, -1: 반시계 방향
    {
        Transform t = Target();
        if (t == null) return;

        operationCount++;                   // 누른 것 자체가 조작 (막혀도 셈, 이동과 같은 기준)
        placeFurniture.TryRotate(t, rotateStep * sign);   // 다른 가구에 파고들면 회전 안 함
    }
}