// <copyright file="WeeklyPlanTaskUserControlModel.cs" company="MaaAssistantArknights">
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
using System.Collections.ObjectModel;
using System.Linq;
using MaaWpfGui.Configuration.Single.MaaTask;
using MaaWpfGui.Constants;
using MaaWpfGui.Extensions;
using MaaWpfGui.Helper;
using MaaWpfGui.Models;
using MaaWpfGui.Models.AsstTasks;
using MaaWpfGui.Utilities.ValueType;
using MaaWpfGui.ViewModels.Dialogs;
using MaaWpfGui.ViewModels.UI;
using Stylet;
using static MaaWpfGui.Main.AsstProxy;

namespace MaaWpfGui.ViewModels.UserControl.TaskQueue;

public sealed class WeeklyPlanTaskUserControlModel : TaskSettingsViewModel
{
    private static readonly DayOfWeek[] _days =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    private WeeklyPlanTask? _currentPlan;

    private WeeklyPlanTaskUserControlModel()
    {
        LocalizationHelper.LanguageChanged += RefreshLocalization;
    }

    public static WeeklyPlanTaskUserControlModel Instance { get; } = new();

    public IReadOnlyList<DayColumn> Days { get => field; private set => SetAndNotify(ref field, value); } = [];

    public void OpenPlanner()
    {
        if (_currentPlan is not { } plan)
        {
            return;
        }

        var stages = Instances.StageManager.GetStageList()
            .Where(stage => stage.Activity is { IsResourceCollection: true })
            .OrderBy(stage => stage.Value, StringComparer.Ordinal)
            .ToArray();
        var entries = plan.Entries ?? [];
        Days = [.. _days.Select(day => new DayColumn(day, entries.Where(entry => entry is not null && entry.Day == day), stages, SavePlan))];
        Instances.WindowManager.ShowDialog(new WeeklyPlanDialogViewModel(this));
    }

    public override void RefreshUI(BaseTask baseTask)
    {
        if (baseTask is not WeeklyPlanTask plan)
        {
            return;
        }

        _currentPlan = plan;
    }

    public override (bool? IsSuccess, IEnumerable<int> TaskId) SerializeTask(BaseTask? baseTask, int? taskId = null)
    {
        if (baseTask is not WeeklyPlanTask plan || taskId != null)
        {
            return (null, []);
        }

        var day = DateTime.UtcNow.ToYjDateTime().DayOfWeek;
        var ids = new List<int>();
        foreach (var entry in plan.GetEntriesForDay(day))
        {
            var stage = Instances.StageManager.GetStageInfo(entry.Stage);
            if (stage.Activity is not { IsResourceCollection: true } || stage.IsHidden || !stage.IsStageOpen(day))
            {
                Instances.TaskQueueViewModel.AddLog(
                    LocalizationHelper.GetStringFormat("TaskQueue.WeeklyPlan.StageUnavailable", entry.Stage),
                    UiLogColor.Warning);
                continue;
            }

            var fight = new AsstFightTask
            {
                Stage = entry.Stage,
                MaxTimes = entry.Count,
                Series = 0,
                ReportToPenguin = SettingsViewModel.ThirdPartyServiceSettings.EnablePenguin,
                ReportToYituliu = SettingsViewModel.ThirdPartyServiceSettings.EnableYituliu,
                PenguinId = SettingsViewModel.ThirdPartyServiceSettings.PenguinId,
                ServerType = Instances.SettingsViewModel.ServerType,
                ClientType = SettingsViewModel.GameSettings.ClientType,
            };
            var (success, id) = Instances.AsstProxy.AsstAppendTaskWithEncoding(TaskType.WeeklyPlan, fight);
            if (!success || id <= 0)
            {
                return (false, []);
            }

            ids.Add(id);
        }

        return (ids.Count > 0 ? true : null, ids);
    }

    private void SavePlan()
    {
        var entries = Days.SelectMany(day => day.Rows.Select(row => new WeeklyPlanTask.PlanEntry(day.Day, row.Stage, row.Count))).ToList();
        SetTaskConfig<WeeklyPlanTask>(
            plan => !ReferenceEquals(plan, _currentPlan) || (plan.Entries ?? []).SequenceEqual(entries),
            plan => plan.Entries = entries);
    }

    private void RefreshLocalization()
    {
        foreach (var day in Days)
        {
            day.RefreshLocalization();
        }
    }

    public sealed class DayColumn : PropertyChangedBase
    {
        private readonly Action _savePlan;

        internal DayColumn(DayOfWeek day, IEnumerable<WeeklyPlanTask.PlanEntry> entries, IReadOnlyList<StageInfo> stages, Action savePlan)
        {
            Day = day;
            _savePlan = savePlan;
            var savedEntries = entries.ToArray();
            var savedStages = savedEntries.Select(entry => entry.Stage).Where(stage => !string.IsNullOrEmpty(stage)).ToHashSet();
            var regularOptions = stages
                .Where(stage => savedStages.Contains(stage.Value) || stage.OpenDaysOfWeek is not { } days || !days.Any() || days.Contains(day))
                .Select(stage => new LocalizedEntry<string>(stage.Value, stage.DisplayKey ?? stage.Value))
                .ToArray();
            var missingOptions = savedStages.Except(regularOptions.Select(option => option.Value))
                .Select(stage => new LocalizedEntry<string>(stage, stage));
            StageOptions = new([.. regularOptions, .. missingOptions]);
            Rows = [.. savedEntries.Select(entry => new PlanRow(this, entry.Stage, entry.Count, savePlan))];
        }

        public DayOfWeek Day { get; }

        public string Header => LocalizationHelper.CustomCultureInfo.DateTimeFormat.GetDayName(Day);

        public ObservableCollection<PlanRow> Rows { get; }

        public LocalizedObservableList<string> StageOptions { get; }

        public void AddRow()
        {
            Rows.Add(new PlanRow(this, string.Empty, 1, _savePlan));
            RowsChanged();
        }

        internal void Move(PlanRow row, int offset)
        {
            var index = Rows.IndexOf(row);
            var target = index + offset;
            if (index >= 0 && target >= 0 && target < Rows.Count)
            {
                Rows.Move(index, target);
                RowsChanged();
            }
        }

        internal void Remove(PlanRow row)
        {
            if (Rows.Remove(row))
            {
                RowsChanged();
            }
        }

        internal void RefreshLocalization()
        {
            NotifyOfPropertyChange(nameof(Header));
            StageOptions.RefreshLocalization();
        }

        private void RowsChanged()
        {
            foreach (var row in Rows)
            {
                row.RefreshMoveActions();
            }

            _savePlan();
        }
    }

    public sealed class PlanRow : PropertyChangedBase
    {
        private readonly DayColumn _column;
        private readonly Action _savePlan;
        private string _stage;
        private int _count;

        public PlanRow(DayColumn column, string stage, int count, Action savePlan)
        {
            _column = column;
            _stage = stage ?? string.Empty;
            _count = Math.Clamp(count, 1, WeeklyPlanTask.MaximumRuns);
            _savePlan = savePlan;
        }

        public LocalizedObservableList<string> StageOptions => _column.StageOptions;

        public string Stage
        {
            get => _stage;
            set
            {
                if (value != null && SetAndNotify(ref _stage, value))
                {
                    _savePlan();
                }
            }
        }

        public int Count
        {
            get => _count;
            set
            {
                if (SetAndNotify(ref _count, Math.Clamp(value, 1, WeeklyPlanTask.MaximumRuns)))
                {
                    _savePlan();
                }
            }
        }

        public bool CanMoveUp => _column.Rows.IndexOf(this) > 0;

        public bool CanMoveDown => _column.Rows.IndexOf(this) is var index && index >= 0 && index < _column.Rows.Count - 1;

        public void MoveUp() => _column.Move(this, -1);

        public void MoveDown() => _column.Move(this, 1);

        public void Remove() => _column.Remove(this);

        internal void RefreshMoveActions()
        {
            NotifyOfPropertyChange(nameof(CanMoveUp));
            NotifyOfPropertyChange(nameof(CanMoveDown));
        }
    }
}
