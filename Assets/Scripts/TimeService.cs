using System;
using UnityEngine;
using UnityUtils; // 引入包含 Observable<T> 响应式属性的工具库

public class TimeService
{
    // 核心配置：读取 ScriptableObject 中的时间规则
    private readonly TimeSettings settings;
    // 当前游戏内的精确时间（包含年月日时分秒）
    private DateTime currentTime;
    // 日出和日落的具体时间点（只包含时分秒）
    private readonly TimeSpan sunriseTime;
    private readonly TimeSpan sunsetTime;

    // 响应式属性：外界只需要订阅它们，就能自动感知“白天/黑夜”以及“当前小时”的变化
    private readonly Observable<bool> isDayTime;
    private readonly Observable<int> currentHour;

    // 核心事件：当触发日出、日落或整点时，向外发送通知
    public event Action OnSunrise = delegate { };
    public event Action OnSunset = delegate { };
    public event Action OnHourChange = delegate { };

    // 构造函数：接收外部传入的 TimeSettings 配置，并完成核心数据的初始化
    public TimeService(TimeSettings settings)
    {
        this.settings = settings;
        // 核心逻辑：将 DateTime 的日期部分清零，然后加上配置中的起始小时，精准设定游戏开局时间
        currentTime = DateTime.Now.Date + TimeSpan.FromHours(settings.startHour);
        sunriseTime = TimeSpan.FromHours(settings.sunriseHour);
        sunsetTime = TimeSpan.FromHours(settings.sunSetHour);

        // 初始化响应式属性，将当前的昼夜状态和小时数作为初始值
        isDayTime = new Observable<bool>(IsDayTime());
        currentHour = new Observable<int>(currentTime.Hour);

        // 核心事件转发：当 isDayTime 的值发生变化时，根据新的状态（白天或黑夜）触发对应的 OnSunrise 或 OnSunset 事件
        isDayTime.ValueChanged += day => (day ? OnSunrise : OnSunset)?.Invoke();
        // 当小时数发生变化时（比如从 12 点变成 13 点），触发整点事件
        currentHour.ValueChanged += _ => OnHourChange?.Invoke();
    }
    
    // 核心驱动方法：由外部（如 MonoBehaviour 的 Update）每帧调用，推动时间流逝
    public void UpdateTime(float deltaTime)
    {
        // 核心算法：当前时间 = 原时间 + (真实流逝秒数 * 时间倍率)
        currentTime = currentTime.AddSeconds(deltaTime * settings.timeMultiplier);
        
        // 更新响应式属性，如果值发生变化，会自动触发绑定的 ValueChanged 事件
        isDayTime.Value = IsDayTime();
        currentHour.Value = currentTime.Hour;
    }

    // 核心数学算法：计算太阳/月亮在天空中的旋转角度（用于驱动光照方向）
    public float CalculateSunAngle()
    {
        bool isDay = IsDayTime(); // 判断当前是白天还是黑夜
        // 如果是白天，太阳从 0 度（地平线）转到 180 度（落山）；如果是黑夜，月亮从 180 度转到 360/0 度
        float startDegree = isDay ? 0 : 180;
        // 确定当前阶段的起始时间（白天从日出开始，黑夜从日落开始）
        TimeSpan start = isDay ? sunriseTime : sunsetTime;
        // 确定当前阶段的结束时间
        TimeSpan end = isDay ? sunsetTime : sunriseTime;

        // 计算当前阶段（白天或黑夜）的总时长
        TimeSpan totalTime = CalculateDifference(start, end);
        // 计算从阶段开始到现在已经流逝的时间
        TimeSpan elapsedTime = CalculateDifference(start, currentTime.TimeOfDay);

        // 计算流逝时间占总时长的百分比（0 到 1 之间）
        double percentage = elapsedTime.TotalMinutes / totalTime.TotalMinutes;
        // 使用 Mathf.Lerp 将百分比映射为 0~180 或 180~360 的角度，实现太阳/月亮的平滑转动
        return Mathf.Lerp(startDegree, startDegree + 180, (float)percentage);
    }

    // 对外暴露的只读属性：供外界获取当前的精确游戏时间
    public DateTime CurrentTime => currentTime;
    
    // 判断当前是否处于白天（时间在日出之后且日落之前）
    private bool IsDayTime() => currentTime.TimeOfDay > sunriseTime && currentTime.TimeOfDay < sunsetTime;

    // 核心数学工具：计算两个时间点之间的正向差值（处理跨午夜的情况，比如从 23 点到次日 1 点）
    private TimeSpan CalculateDifference(TimeSpan from, TimeSpan to)
    {
        TimeSpan difference = to - from;
        // 如果差值为负数（说明跨天了），则加上 24 小时进行修正
        return difference.TotalHours < 0 ? difference + TimeSpan.FromHours(24) : difference;
    }
}