using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(CRoomLighting))]
public sealed class CCafeEvening : MonoBehaviour
{
    private static readonly int _TRAM_ID = Shader.PropertyToID("_RoomTram");

    [SerializeField] private Camera _hallCamera;
    [SerializeField] private Transform _tram;
    [SerializeField] private Mesh _lights;
    [SerializeField] private Material _glow;
    [SerializeField, Min(.1f)] private float _duration = 1.16f;

    private CRoomLighting _room;
    private CommandBuffer _commands;
    private float _progress;
    private bool _enteredHall;

    private void OnEnable()
    {
        _room = GetComponent<CRoomLighting>();

        if (_hallCamera == null || _lights == null || _glow == null) return;

        _commands = new CommandBuffer { name = "Evening Lights" };
        _commands.DrawMesh(_lights, Matrix4x4.identity, _glow, 0, 0);
    }

    private void LateUpdate()
    {
        if (_hallCamera == null) return;

        if (!_enteredHall)
        {
            if (!_hallCamera.gameObject.activeInHierarchy) return;

            _enteredHall = true;
        }

        CGameManager manager = CGameManager.Instance;

        if (manager == null) return;

        float target = manager.BusinessState == EBusinessState.Closed ? 1f : 0f;

        if (_progress != target)
        {
            bool wasDay = _progress == 0f;
            _progress = Mathf.MoveTowards(_progress, target, Mathf.Min(Time.unscaledDeltaTime, .05f) / _duration);
            _room.SetEvening(Mathf.SmoothStep(0f, 1f, _progress));

            if (_commands != null && wasDay && _progress > 0f)
            {
                _hallCamera.AddCommandBuffer(CameraEvent.AfterForwardAlpha, _commands);
            }

            else if (_commands != null && !wasDay && _progress == 0f)
            {
                _hallCamera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _commands);
            }
        }

        if (_progress <= 0f || !_hallCamera.isActiveAndEnabled) return;

        if (_tram != null) Shader.SetGlobalVector(_TRAM_ID, _tram.position);
    }

    private void OnDisable()
    {
        if (_commands != null)
        {
            if (_hallCamera != null && _progress > 0f)
            {
                _hallCamera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _commands);
            }

            _commands.Release();
            _commands = null;
        }

        _progress = 0f;
        _enteredHall = false;

        if (_room != null && _room.isActiveAndEnabled) _room.SetEvening(0f);
    }
}
