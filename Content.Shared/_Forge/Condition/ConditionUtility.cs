namespace Content.Shared._Forge.Condition;


/// <summary>
///     Градации визуального состояния предмета (оружия или брони) при осмотре.
/// </summary>
public enum ConditionState : byte
{
    Ideal,
    Good,
    Worn,
    Damaged,
    Critical,
    Broken,
}


/// <summary>
///     Общая математика прочности, кривой деградации и форматирования осмотра для систем состояния (_Forge).
/// </summary>
public static class ConditionUtility
{
    public const float PercentEpsilon = 0.0001f;

    public static bool IsBroken(float condition, float brokenThreshold)
        => condition <= brokenThreshold;

    public static float GetFraction(float condition, float maxCondition)
        => maxCondition <= 0f ? 0f : Math.Clamp(condition / maxCondition, 0f, 1f);

    public static float GetPercent(float condition, float maxCondition)
        => GetFraction(condition, maxCondition) * 100f;

    public static bool IsIdeal(float condition, float maxCondition, float idealThreshold)
        => GetPercent(condition, maxCondition) + PercentEpsilon >= idealThreshold;

    /// <summary>
    ///     Округляет процент вниз (Floor), чтобы предмет при 59.9% прочности никогда не отображался как 60%,
    ///     а при 0.1% не отображался как 0% до реальной поломки.
    /// </summary>
    public static int FormatPercent(float condition, float maxCondition, float brokenThreshold)
    {
        if (IsBroken(condition, brokenThreshold))
            return 0;

        if (condition >= maxCondition)
            return 100;

        return Math.Clamp((int) MathF.Floor(GetPercent(condition, maxCondition) + PercentEpsilon), 1, 99);
    }

    /// <summary>
    ///     Возвращает прогресс деградации от 0.0 (штрафов нет) до 1.0 (максимальный штраф у порога поломки).
    /// </summary>
    public static float GetDegradationProgress(
        float condition,
        float maxCondition,
        float brokenThreshold,
        float degradationStart,
        float degradationCurve)
    {
        var percent = GetPercent(condition, maxCondition);
        var brokenPercent = maxCondition > 0f
            ? Math.Clamp(brokenThreshold / maxCondition * 100f, 0f, 100f)
            : 0f;
        var startPercent = Math.Clamp(degradationStart, brokenPercent, 100f);

        if (percent + PercentEpsilon >= startPercent)
            return 0f;

        if (percent <= brokenPercent)
            return 1f;

        var window = startPercent - brokenPercent;
        if (window <= 0f)
            return 1f;

        var linear = Math.Clamp((startPercent - percent) / window, 0f, 1f);
        var curve = Math.Max(degradationCurve, 0.01f);
        return Math.Clamp(MathF.Pow(linear, curve), 0f, 1f);
    }

    public static ConditionState GetState(
        float condition,
        float maxCondition,
        float brokenThreshold,
        float wornThreshold,
        float damagedThreshold,
        float criticalThreshold,
        float idealThreshold = float.PositiveInfinity)
    {
        if (IsBroken(condition, brokenThreshold))
            return ConditionState.Broken;

        // Сравниваем по тому же целому проценту, который видит игрок в окне осмотра,
        // чтобы при одинаковой цифре процента никогда не показывались разные текстовые статусы.
        var displayPercent = FormatPercent(condition, maxCondition, brokenThreshold);

        if (displayPercent <= criticalThreshold)
            return ConditionState.Critical;

        if (displayPercent <= damagedThreshold)
            return ConditionState.Damaged;

        if (displayPercent < wornThreshold)
            return ConditionState.Worn;

        if (displayPercent >= idealThreshold)
            return ConditionState.Ideal;

        return ConditionState.Good;
    }

    public static string GetStateId(ConditionState state) => state switch
    {
        ConditionState.Ideal => "ideal",
        ConditionState.Good => "good",
        ConditionState.Worn => "worn",
        ConditionState.Damaged => "damaged",
        ConditionState.Critical => "critical",
        _ => "broken",
    };

    public static string GetStateColor(ConditionState state) => state switch
    {
        ConditionState.Ideal => "#38BDF8",
        ConditionState.Good => "#4CAF50",
        ConditionState.Worn => "#EAB308",
        ConditionState.Damaged => "#F97316",
        ConditionState.Critical => "#EF4444",
        _ => "#B91C1C",
    };

    /// <summary>
    ///     Формирует локализованную строку состояния для окна осмотра (Examine) по префиксу локали
    ///     (например, "gun-condition" или "armor-condition").
    /// </summary>
    public static string FormatExamineStateLine(
        string locPrefix,
        float condition,
        float maxCondition,
        float brokenThreshold,
        float wornThreshold,
        float damagedThreshold,
        float criticalThreshold,
        out ConditionState state,
        float idealThreshold = float.PositiveInfinity)
    {
        var percent = FormatPercent(condition, maxCondition, brokenThreshold);
        state = GetState(
            condition,
            maxCondition,
            brokenThreshold,
            wornThreshold,
            damagedThreshold,
            criticalThreshold,
            idealThreshold);

        return Loc.GetString(
            $"{locPrefix}-examine-state",
            ("state", Loc.GetString($"{locPrefix}-state-{GetStateId(state)}")),
            ("color", GetStateColor(state)),
            ("value", percent));
    }
}
