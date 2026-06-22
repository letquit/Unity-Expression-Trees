using System;
using System.Linq.Expressions;
using UnityEngine;

/// <summary>
/// 【表达式树条件分支演示】
/// 
/// 核心能力：在运行时动态构建 if-else / 三元表达式逻辑并编译为委托
/// 
/// 等价于生成如下 C# 代码：
///   (int health) => health < 30 ? "High" : "Low"
/// 
/// 与前几课的知识整合：
/// - 参数声明 (Parameter)     ← 第1课属性访问
/// - 常量注入 (Constant)      ← 本课新增核心
/// - 比较运算 (LessThan)      ← 第3课算术运算的扩展
/// - 条件分支 (Condition)     ← 本课新增核心
/// 
/// Unity 实战应用场景：
/// - AI 行为选择：血量低于阈值 → 逃跑，否则 → 追击
/// - 状态机转换条件：从 JSON 加载 "health < 30" 作为转换守卫
/// - 对话系统分支：根据好感度/任务状态选择不同回复
/// - Modding 条件系统：允许 Mod 作者自定义触发条件
/// </summary>
public class NPCBehaviorDemo : MonoBehaviour
{
    private void Start()
    {
        // 编译行为评估委托（初始化阶段完成，缓存复用）
        var aggressionEvaluator = CreateBehaviorEvaluator();
        var playerHealth = 50;
        
        // 调用性能等同于手写的三元表达式
        var aggressionLevel = aggressionEvaluator(playerHealth);
        Debug.Log($"Aggression Level: {aggressionLevel}"); // 输出: Aggression Level: Low
        
        // 验证边界值
        Debug.Log(aggressionEvaluator(29)); // 输出: High
        Debug.Log(aggressionEvaluator(30)); // 输出: Low （注意：< 不包含等于）
    }

    /// <summary>
    /// 【核心工厂方法】构建基于血量的行为评估器
    /// 
    /// Expression API 比较运算速查：
    /// - Expression.LessThan(a, b)        → a < b
    /// - Expression.LessThanOrEqual(a, b) → a <= b
    /// - Expression.GreaterThan(a, b)     → a > b
    /// - Expression.Equal(a, b)           → a == b
    /// - Expression.NotEqual(a, b)        → a != b
    /// - Expression.AndAlso(a, b)         → a && b （短路求值）
    /// - Expression.OrElse(a, b)          → a || b （短路求值）
    /// 
    /// ⚠️ AndAlso/OrElse vs And/Or:
    /// AndAlso/OrElse 支持短路求值（左侧为 false/true 时不计算右侧）
    /// And/Or 始终计算两侧，仅在位运算场景使用
    /// </summary>
    public Func<int, string> CreateBehaviorEvaluator()
    {
        // Step 1: 声明输入参数
        var health = Expression.Parameter(typeof(int), "health");

        // Step 2: 构建比较条件
        // Expression.Constant 将编译期已知值嵌入表达式树
        // ⚠️ Constant 的值在 Compile 后不可变，如需动态阈值应改为参数
        var condition = Expression.LessThan(
            health, 
            Expression.Constant(30)  // 阈值硬编码为 30
        );

        // Step 3: 构建两个分支的返回值
        // ⚠️ 关键约束：ifTrue 和 ifFalse 的类型必须完全一致
        // 如果类型不同，Compile() 将抛出 ArgumentException
        // 如需不同类型，需用 Expression.Convert 统一为共同基类（如 object）
        var ifTrue = Expression.Constant("High");   // Type: String
        var ifFalse = Expression.Constant("Low");   // Type: String

        // Step 4: 🔑 组合为条件表达式
        // Expression.Condition 等价于 C# 的三元运算符 ?:
        // 整个节点的类型 = ifTrue.Type（必须 == ifFalse.Type）
        // 
        // 💡 嵌套条件实现 else-if：
        // Expression.Condition(cond1, result1,
        //     Expression.Condition(cond2, result2, defaultResult))
        var body = Expression.Condition(condition, ifTrue, ifFalse);

        // Step 5: 封装为 Lambda 并编译
        return Expression.Lambda<Func<int, string>>(body, health).Compile();
    }
}