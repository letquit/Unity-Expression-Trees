using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 【Hero 数据组件】表达式树状态机的数据源 + 交互式调试工具
/// 
/// 在 EnemyStateMachine 表达式树中的角色：
///   Expression.Property(heroParam, "Health")   → 读取此类的 Health 属性
///   Expression.Property(heroParam, "Distance") → 读取此类的 Distance 属性
/// 
/// ⚠️ AOT / IL2CPP 关键警告：
/// 由于 EnemyStateMachine 通过 Expression.Property(string) 以反射方式访问
/// Health 和 Distance 属性，IL2CPP 可能因"未检测到静态引用"而裁剪它们。
/// 必须添加 [Preserve] 或在 link.xml 中保留，否则 AOT 构建后运行时会抛出
/// ArgumentException: Property 'Health' is not defined for type 'Hero'
/// </summary>
public class Hero : MonoBehaviour
{
    /// <summary>
    /// 英雄当前生命值
    /// 状态机阈值：Health < 30 时触发 Enemy.Attack
    /// 
    /// 💡 设计注意：此处使用自动属性 { get; set; }
    /// Expression.Property(string) 查找的是 PropertyInfo，
    /// 如果改为 public field 则需改用 Expression.Field(string)
    /// 两者在表达式树中不可互换！
    /// </summary>
    public int Health { get; set; } = 50;

    /// <summary>
    /// 英雄与敌人的实时距离
    /// 状态机阈值：Distance < 10f 时触发 Enemy.Taunt，否则 Enemy.Patrol
    /// 
    /// ⚠️ 类型匹配警告：
    /// EnemyStateMachine 中常量写为 Expression.Constant(10f)（float）
    /// 此属性也必须为 float。若误写为 int，Expression.LessThan
    /// 会在构建时抛出 ArgumentException: Binary operator not defined
    /// </summary>
    public float Distance { get; set; } = 20f;

    private void Update()
    {
        // === 实时更新 Distance ===
        // ⚠️ 性能隐患：FindAnyObjectByType 每帧执行 O(n) 场景遍历
        // 生产环境应改为：
        //   - Start() 中缓存引用
        //   - 事件驱动更新（敌人移动时才重算）
        //   - Physics.OverlapSphere 空间查询
        var enemy = FindAnyObjectByType<Enemy>();
        if (enemy != null)
        {
            Distance = Vector3.Distance(transform.position, enemy.transform.position);
        }

        // === 交互式调试入口 ===
        // 按空格键扣血，用于手动触发状态机阈值切换
        // 测试流程：
        //   Health=50 → Enemy.Patrol/Taunt（取决于距离）
        //   按3次空格 → Health=20 → Enemy.Attack（验证 heroLowHealth 分支）
        //   再按2次空格 → Health=0 → 仍为 Attack（验证无下限保护）
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            Health -= 10;
            Debug.Log($"Hero Health:{Health}");
            
            // 💡 建议增加：Health = Mathf.Max(0, Health);
            // 防止负值导致状态机出现未预期的边界行为
        }
    }
}