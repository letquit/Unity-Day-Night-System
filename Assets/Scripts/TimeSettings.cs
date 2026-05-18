using UnityEngine;

// [CreateAssetMenu] 特性：让你在 Unity 编辑器的右键菜单中，可以直接创建这个 ScriptableObject 的配置文件
// fileName 是默认的文件名，menuName 是它在菜单中的分类路径
[CreateAssetMenu(fileName = "TimeSettings", menuName = "TimeSettings")]
public class TimeSettings : ScriptableObject
{
    // 时间倍率：决定游戏内时间流逝的速度（比如 2000 表示游戏内时间比现实快 2000 倍）
    public float timeMultiplier = 2000;
    
    // 游戏开始时的初始时间（这里默认从中午 12 点开始）
    public float startHour = 12;
    
    // 日出时间（早上 6 点，通常用于判断白天/黑夜的切换逻辑，或者触发晨间事件）
    public float sunriseHour = 6;
    
    // 日落时间（傍晚 18 点，用于触发夜晚逻辑、开启路灯或刷出夜间怪物等）
    public float sunSetHour = 18;
}