// <copyright file="WeeklyPlanTask.cs" company="MaaAssistantArknights">
// Part of the MaaWpfGui project, maintained by the MaaAssistantArknights team (Maa Team)
// Copyright (C) 2021-2026 MaaAssistantArknights Contributors
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License v3.0 only as published by
// the Free Software Foundation, either version 3 of the License, or
// any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY
// </copyright>

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using static MaaWpfGui.Main.AsstProxy;

namespace MaaWpfGui.Configuration.Single.MaaTask;

public class WeeklyPlanTask : BaseTask
{
    public const int MaximumRuns = 999;

    public WeeklyPlanTask() => TaskType = TaskType.WeeklyPlan;

    public List<PlanEntry> Entries { get; set; } = [];

    internal IEnumerable<PlanEntry> GetEntriesForDay(DayOfWeek day) => (Entries ?? []).Where(entry =>
        entry is not null && entry.Day == day && !string.IsNullOrEmpty(entry.Stage) && entry.Count is >= 1 and <= MaximumRuns);

    public sealed record PlanEntry(DayOfWeek Day, string Stage, int Count);
}
