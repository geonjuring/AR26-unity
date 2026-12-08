using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class PlaneVisibility : MonoBehaviour
{
    public TMP_Text label;          // 버튼 글자 ("Planes: On/Off")
    ARPlaneManager planeManager;
    bool visible = true;

    void Start()
    {
        planeManager = GetComponent<ARPlaneManager>();   // 같은 XR Origin에 있음
        label.text = "Planes: On";
    }

    void Update()
    {
        // 새로 생기는 판에도 적용되도록 매 프레임 모든 판에 반영
        foreach (ARPlane plane in planeManager.trackables)
            plane.gameObject.SetActive(visible);
    }

    public void Toggle()   // 버튼에서 호출
    {
        visible = !visible;
        label.text = visible ? "Planes: On" : "Planes: Off";
    }
}