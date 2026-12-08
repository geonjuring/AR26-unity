using TMPro;
using UnityEngine;

public class ExperimentManager : MonoBehaviour
{
    public GestureController gestureController;   // 제스처 방식 스크립트
    public GameObject buttonControlsPanel;        // 이동/회전 버튼 6개 묶음 (ButtonControls)
    public TMP_Text modeLabel;                    // 모드 버튼의 글자

    public bool gestureMode = false;              // false: 버튼 방식, true: 제스처 방식

    void Start()
    {
        ApplyMode();   // 시작할 때 현재 모드에 맞게 화면 정리
    }

    public void ToggleMode()   // 모드 버튼에서 호출
    {
        gestureMode = !gestureMode;   // true ↔ false 뒤집기
        ApplyMode();
    }

    void ApplyMode()
    {
        buttonControlsPanel.SetActive(!gestureMode);   // 버튼 모드일 때만 6개 버튼 보이기
        gestureController.enabled = gestureMode;       // 제스처 모드일 때만 제스처 작동
        modeLabel.text = gestureMode ? "Mode: Gesture" : "Mode: Button";
    }
}