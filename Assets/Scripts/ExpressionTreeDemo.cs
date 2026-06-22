using System;
using System.Linq.Expressions; // ⚠️ 核心命名空间：提供构建表达式树的 API
using UnityEngine;

/// <summary>
/// 【表达式树入门演示】
/// 
/// 核心概念：表达式树 (Expression Tree) 是将代码表示为数据结构（树）而非 IL 字节码的技术。
/// 你可以在运行时"组装"这棵树，然后调用 Compile() 将其编译为真正的可执行委托。
/// 
/// 与反射的关键区别：
/// - 反射: 每次调用都经过运行时查找 → 慢（~100ns/次）
/// - 表达式树: 仅首次构建+编译慢，后续调用等同于直接方法调用 → 快（~1ns/次）
/// 
/// 在 Unity 中的典型应用：
/// - 数据驱动 AI：从 JSON/ScriptableObject 读取 "Health > 50" 这样的条件字符串
/// - Modding：允许 Mod 作者用字符串引用游戏对象的任意属性
/// - 可视化脚本：将节点图编译为高性能 C# 委托
/// </summary>
public class ExpressionTreeDemo : MonoBehaviour
{
    private void Start()
    {
        var player = new Player { Health = 100 };
        
        // 🎯 核心演示：通过字符串 "Health" 创建属性读取器
        // 返回的 Func<Player, int> 是一个编译后的委托，调用性能等同于 player.Health
        var healthProperty = CreatePropertyGetter<Player, int>("Health");
        
        Debug.Log($"Player Health: {healthProperty(player)}"); // 输出: Player Health: 100
        
        // ⚠️ 重要提醒：在实际项目中，Compile() 的结果应该被缓存！
        // 不应在 Update 或高频逻辑中重复调用 CreatePropertyGetter
    }

    /// <summary>
    /// 演示动态属性名的实际用途
    /// statName 可以来自配置文件、网络消息或 Mod 脚本
    /// </summary>
    public int GetPlayerStat(Player player, string statName)
    {
        // 💡 生产环境中这里应该有缓存层：
        // Dictionary<string, Func<Player, int>> _getterCache
        var propertyGetter = CreatePropertyGetter<Player, int>(statName);
        return propertyGetter(player);
    }

    /// <summary>
    /// 【核心工厂方法】动态构建属性 getter 委托
    /// 
    /// 构建过程等价于生成如下 C# 代码：
    ///   (T x) => x.PropertyName
    /// 
    /// 泛型约束说明：
    /// - T: 目标对象类型（如 Player）
    /// - TProperty: 属性返回值类型（如 int）
    ///   ⚠️ 调用方必须知道属性类型，否则会在 Compile() 时抛出 ArgumentException
    /// </summary>
    public Func<T, TProperty> CreatePropertyGetter<T, TProperty>(string propertyName)
    {
        // Step 1: 创建参数节点 → 等价于 lambda 中的 "x"
        // Expression.Parameter 创建一个 ParameterExpression 节点
        var param = Expression.Parameter(typeof(T), "x");

        // Step 2: 创建属性访问节点 → 等价于 "x.PropertyName"
        // Expression.Property 通过反射查找属性元数据，但不执行反射调用
        // ⚠️ 如果 propertyName 不存在，此处会抛出 ArgumentException
        var property = Expression.Property(param, propertyName);

        // Step 3: 将参数和属性访问组合为 Lambda 表达式树
        // 此时仍只是数据结构，尚未生成任何可执行代码
        var lambda = Expression.Lambda<Func<T, TProperty>>(property, param);

        // Step 4: 🔥 编译为真正的 IL 委托
        // 这一步有显著开销（微秒级），但只需执行一次
        // 返回的委托可无限次调用，性能与手写 lambda 完全一致
        return lambda.Compile();
    }
}

/// <summary>
/// 测试用的数据类
/// 使用自动属性以兼容 Expression.Property
/// ⚠️ 注意：Expression.Property 只能访问 Property，不能访问 Field
/// 如需访问字段，应改用 Expression.Field()
/// </summary>
public class Player
{
    public int Health { get; set; }

    public void TakeDamage(int damage)
    {
        Debug.Log($"Took {damage} damage!");
    }
}