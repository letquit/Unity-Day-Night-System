using System;
using Sirenix.OdinInspector; // 引入 Odin 插件，用于实现 [InlineEditor] 等高级 Inspector 功能
using TMPro;
using UnityEngine;
using UnityEngine.Rendering; // 引入 Unity 后处理系统（Volume Framework）
using UnityEngine.Rendering.Universal; // 引入 URP 渲染管线相关接口

public class TimeManager : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timeText; // 用于显示游戏内时间的 UI 文本

    [SerializeField] private Light sun; // 场景中的太阳主光源
    [SerializeField] private Light moon; // 场景中的月亮补光
    [SerializeField] private AnimationCurve lightIntensityCurve; // 光照强度曲线：根据太阳高度动态计算亮度
    [SerializeField] private float maxSunIntensity = 1.5f; // 太阳的最大亮度
    [SerializeField] private float maxMoonIntensity = 0.3f; // 月亮的最大亮度

    [SerializeField] private Color dayAmbientLight; // 白天的环境光颜色（如明亮的浅蓝色）
    [SerializeField] private Color nightAmbientLight; // 夜晚的环境光颜色（如深邃的藏青色）
    [SerializeField] private Volume volume; // URP 的全局后处理 Volume（用于控制整体色调）
    [SerializeField] private Material skyboxMaterial; // 天空盒材质（用于实现白天/夜晚天空的平滑过渡）

    [SerializeField] private RectTransform dial; // UI 时钟的表盘或指针
    private float initialDialRotation; // 记录表盘在编辑器中的初始旋转角度，用于修正偏移
    
    private ColorAdjustments colorAdjustments; // URP 的“颜色调整”后处理组件
    
    [InlineEditor, SerializeField] private TimeSettings timeSettings; // [InlineEditor] 让你直接在 Inspector 里编辑 TimeSettings 资产，无需跳转窗口！

    private TimeService service; // 底层的昼夜逻辑服务

    // 事件转发器：将底层 TimeService 的事件优雅地暴露给外界（比如其他游戏系统）
    public event Action OnSunrise
    {
        add => service.OnSunrise += value;
        remove => service.OnSunrise -= value;
    }
    
    public event Action OnSunset
    {
        add => service.OnSunset += value;
        remove => service.OnSunset -= value;
    }
    
    public event Action OnHourChange
    {
        add => service.OnHourChange += value;
        remove => service.OnHourChange -= value;
    }
    
    private void Start()
    {
        service = new TimeService(timeSettings); // 实例化底层服务，传入配置
        volume.profile.TryGet(out colorAdjustments); // 从全局 Volume 中获取 ColorAdjustments 组件，准备动态修改环境色调
        OnSunrise += () => Debug.Log("Sunrise"); // 订阅日出事件，测试用
        OnSunset += () => Debug.Log("Sunset"); // 订阅日落事件，测试用

        initialDialRotation = dial.rotation.eulerAngles.z; // 记录 UI 表盘的初始角度，防止旋转时出现偏移
    }

    private void Update()
    {
        UpdateTimeOfDay(); // 驱动底层时间流逝，并更新 UI 文本
        RotateSun(); // 根据当前时间旋转太阳、月亮和 UI 表盘
        UpdateLightSettings(); // 动态调整太阳/月亮的亮度以及环境光颜色
        UpdateSkyBlend(); // 控制天空盒材质，实现白天/夜晚天空的平滑渐变

        // 调试快捷键：按下空格键时间流速翻倍
        if (Input.GetKeyDown(KeyCode.Space))
        {
            timeSettings.timeMultiplier *= 2;
        }
        // 调试快捷键：按下左 Shift 键时间流速减半
        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            timeSettings.timeMultiplier /= 2;
        }
    }

    // 核心算法：通过太阳的朝向，动态混合天空盒材质中的 _Blend 参数
    private void UpdateSkyBlend()
    {
        // 计算太阳正前方与天空正上方（Vector3.up）的点积。太阳越高，点积越接近 1
        float dotProduct = Vector3.Dot(sun.transform.forward, Vector3.up);
        // 将点积代入曲线，计算出 0~1 的混合系数，并赋值给天空盒材质的 _Blend 属性
        float blend = Mathf.Lerp(0, 1, lightIntensityCurve.Evaluate(dotProduct));
        skyboxMaterial.SetFloat("_Blend", blend);
    }

    // 核心算法：根据太阳高度，同步调整光源亮度与全局环境色调
    private void UpdateLightSettings()
    {
        // 计算太阳正前方与地面正下方（Vector3.down）的点积。太阳越接近地平线，点积越接近 1
        float dotProduct = Vector3.Dot(sun.transform.forward, Vector3.down);
        // 太阳亮度：太阳越高（dotProduct 越大），亮度越强
        sun.intensity = Mathf.Lerp(0, maxSunIntensity, lightIntensityCurve.Evaluate(dotProduct));
        // 月亮亮度：太阳越高，月亮越暗（反之亦然）
        moon.intensity = Mathf.Lerp(maxMoonIntensity, 0, lightIntensityCurve.Evaluate(dotProduct));
        
        if (colorAdjustments == null) return;
        // 环境色调：根据太阳高度，在“夜晚深色”与“白天亮色”之间平滑插值
        colorAdjustments.colorFilter.value =
            Color.Lerp(nightAmbientLight, dayAmbientLight, lightIntensityCurve.Evaluate(dotProduct));
    }
    
    // 核心算法：驱动太阳、月亮以及 UI 表盘的整体旋转
    private void RotateSun()
    {
        // 从底层服务获取太阳当前的实时角度（0~360度）
        float rotation = service.CalculateSunAngle();
        // 绕世界坐标的 X 轴（Vector3.right）旋转，模拟日升日落
        sun.transform.rotation = Quaternion.AngleAxis(rotation, Vector3.right);
        // 同步旋转 UI 表盘，并加上初始偏移量以保证视觉对齐
        dial.rotation = Quaternion.Euler(0, 0, rotation + initialDialRotation);
    }

    // 驱动底层时间流逝，并将时间格式化显示在 UI 上
    private void UpdateTimeOfDay()
    {
        service.UpdateTime(Time.deltaTime);
        if (timeText != null)
        {
            // 将 DateTime 格式化为 "时:分" 的字符串显示（如 14:05）
            timeText.text = service.CurrentTime.ToString("hh:mm");
        }
    }
}