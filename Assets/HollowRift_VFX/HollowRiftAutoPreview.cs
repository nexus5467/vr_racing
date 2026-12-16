using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public class HollowRiftAutoPreview : MonoBehaviour
{
#if UNITY_EDITOR
    private ParticleSystem[] _particles;
    private double _lastTime;

    private void OnEnable()
    {
        _particles = GetComponentsInChildren<ParticleSystem>(true);
        _lastTime = EditorApplication.timeSinceStartup;
        EditorApplication.update -= EditorTick;
        EditorApplication.update += EditorTick;
    }

    private void OnDisable()
    {
        EditorApplication.update -= EditorTick;
    }

    private void EditorTick()
    {
        // 游戏运行时交给 Unity 原生粒子系统，不干预
        if (Application.isPlaying || this == null || !isActiveAndEnabled)
            return;

        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - _lastTime);
        if (dt < 0.016f) return;
        _lastTime = now;
        dt = Mathf.Min(dt, 0.05f);

        // 选中父物体或粒子自身时交给 Unity 自带预览，避免双倍加速
        Transform active = Selection.activeTransform;
        if (active != null && (active == transform || (active.IsChildOf(transform) && active.GetComponent<ParticleSystem>() != null)))
            return;

        if (_particles == null || _particles.Length == 0)
            _particles = GetComponentsInChildren<ParticleSystem>(true);

        foreach (var ps in _particles)
        {
            if (ps != null && ps.gameObject.activeInHierarchy)
            {
                bool needRestart = ps.particleCount == 0 && ps.time == 0f;
                ps.Simulate(dt, false, needRestart, true);
            }
        }

        SceneView.RepaintAll();
    }
#endif
}