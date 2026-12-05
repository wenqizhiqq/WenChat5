namespace WenChat5.Services;

/// <summary>上班日的一项工作任务。</summary>
public readonly record struct WorkTask(int Hour, string Label);

/// <summary>
/// 工作日任务规划：把"此刻在做什么任务""当前思绪关联到哪个任务"这类
/// 纯逻辑抽出来，便于后台单元测试（不依赖界面）。
/// </summary>
public static class WorkDayPlanner
{
    public const double DayStart = 8;
    public const double DayEnd = 19;

    public static IReadOnlyList<WorkTask> Tasks { get; } = new[]
    {
        new WorkTask(8, "通勤"),
        new WorkTask(9, "晨会"),
        new WorkTask(10, "处理邮件"),
        new WorkTask(11, "需求评审"),
        new WorkTask(12, "午餐"),
        new WorkTask(13, "写代码"),
        new WorkTask(14, "联调接口"),
        new WorkTask(15, "代码评审"),
        new WorkTask(16, "修复缺陷"),
        new WorkTask(17, "写日报"),
        new WorkTask(18, "下班")
    };

    // 思绪关键词 → 工作任务
    private static readonly (string Key, string Task)[] ConceptMap =
    {
        ("会", "晨会"), ("汇报", "晨会"), ("讨论", "晨会"), ("沟通", "晨会"), ("团队", "晨会"),
        ("客户", "晨会"), ("领导", "晨会"), ("评审", "代码评审"), ("检查", "代码评审"),
        ("需求", "需求评审"), ("方案", "需求评审"),
        ("邮件", "处理邮件"), ("文档", "处理邮件"), ("消息", "处理邮件"),
        ("代码", "写代码"), ("程序", "写代码"), ("开发", "写代码"), ("编程", "写代码"),
        ("实现", "写代码"), ("算法", "写代码"), ("学习", "写代码"), ("工作", "写代码"),
        ("接口", "联调接口"), ("调试", "联调接口"), ("联调", "联调接口"), ("测试", "联调接口"),
        ("缺陷", "修复缺陷"), ("bug", "修复缺陷"), ("Bug", "修复缺陷"), ("错误", "修复缺陷"),
        ("问题", "修复缺陷"), ("故障", "修复缺陷"),
        ("日报", "写日报"), ("总结", "写日报"), ("数据", "写日报"), ("报告", "写日报"),
        ("下班", "下班"), ("回家", "下班"), ("休息", "下班"),
        ("午餐", "午餐"), ("吃", "午餐"), ("饭", "午餐"),
        ("通勤", "通勤"), ("上班", "通勤"), ("路", "通勤")
    };

    /// <summary>当前时刻对应的任务；未上班返回 null。</summary>
    public static WorkTask? CurrentTask(DateTime now)
    {
        if (HourOf(now) < DayStart) return null;

        WorkTask? current = null;
        foreach (var task in Tasks)
            if (task.Hour <= now.Hour) current = task;
        return current;
    }

    /// <summary>把一段思绪文字关联到今天的某个任务。</summary>
    public static WorkTask? RelatedTask(string? context)
    {
        if (string.IsNullOrWhiteSpace(context)) return null;

        foreach (var (key, taskLabel) in ConceptMap)
        {
            if (!context.Contains(key, StringComparison.Ordinal)) continue;
            foreach (var task in Tasks)
                if (task.Label == taskLabel) return task;
        }
        return null;
    }

    /// <summary>工作进度百分比（0~100）。</summary>
    public static double Progress(DateTime now)
    {
        var hour = Math.Clamp(HourOf(now), DayStart, DayEnd);
        return (hour - DayStart) / (DayEnd - DayStart) * 100;
    }

    /// <summary>未上班 / 已下班 / 当前任务名。</summary>
    public static string StatusText(DateTime now)
    {
        var hour = HourOf(now);
        if (hour < DayStart) return "未上班";
        if (hour >= DayEnd) return "已下班";
        return CurrentTask(now)?.Label ?? "工作中";
    }

    private static double HourOf(DateTime now) => now.Hour + now.Minute / 60.0 + now.Second / 3600.0;
}
