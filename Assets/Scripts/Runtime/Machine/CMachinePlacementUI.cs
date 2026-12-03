using UnityEngine;

public class CMachinePlacementUI : MonoBehaviour
{
    [SerializeField] private Camera _viewCamera;
    [SerializeField] private CMachineSO _coffeeMachine;
    [SerializeField] private CMachineSO _milkMachine;
    [SerializeField] private CMachineSO _waterMachine;

    private CMachineSlot _selectedSlot;

    public bool IsOpen => _selectedSlot != null;

    public void OpenFor(CMachineSlot slot)
    {
        if (slot == null || slot.HasMachine)
        {
            return;
        }

        _selectedSlot = slot;
    }

    public void PlaceMachine(EMachineType type)
    {
        switch (type)
        {
            case EMachineType.CoffeeMachine:
                PlaceMachine(_coffeeMachine);
                break;
            case EMachineType.MilkMachine:
                PlaceMachine(_milkMachine);
                break;
            case EMachineType.WaterMachine:
                PlaceMachine(_waterMachine);
                break;
        }
    }

    public void PlaceMachine(CMachineSO machine)
    {
        if (_selectedSlot == null || machine == null)
        {
            return;
        }

        if (_selectedSlot.TryInstall(machine.BasicModeling, machine))
        {
            Close();
        }
    }

    public void Close()
    {
        _selectedSlot = null;
    }

    private void OnGUI()
    {
        if (!IsOpen)
        {
            return;
        }

        Renderer pad = _selectedSlot.GetComponent<Renderer>();
        if (_viewCamera != null && pad != null)
        {
            Vector3 point = _viewCamera.WorldToScreenPoint(pad.bounds.center + Vector3.up * 0.12f);
            if (point.z > 0f)
            {
                GUI.Box(new Rect(point.x - 30f, Screen.height - point.y - 22f, 60f, 22f), "선택");
            }
        }

        const float height = 106f;
        float width = Mathf.Min(320f, Screen.width - 24f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 12f, width, height);
        GUILayout.BeginArea(panel, GUI.skin.box);
        GUILayout.Label("설치할 기계");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("정수기 · 물", GUILayout.Height(42f)))
        {
            PlaceMachine(EMachineType.WaterMachine);
        }
        if (GUILayout.Button("우유기계 · 우유", GUILayout.Height(42f)))
        {
            PlaceMachine(EMachineType.MilkMachine);
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("닫기"))
        {
            Close();
        }
        GUILayout.EndArea();
    }
}
