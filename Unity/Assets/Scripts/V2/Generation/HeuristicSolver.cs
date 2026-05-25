using System.Collections.Generic;
using System.Linq;
using Crossnumbers.V2.Core;
using Crossnumbers.V2.Data;

namespace Crossnumbers.V2.Generation
{
    public sealed class HeuristicSolver
    {
        public HeuristicSolveReport Analyze(
            IReadOnlyList<Slot> selectedSlots,
            IReadOnlyList<NumberEntry> numbers,
            IReadOnlyList<AnchorCell> anchors)
        {
            var report = new HeuristicSolveReport
            {
                TotalSlots = selectedSlots.Count
            };

            if (selectedSlots.Count == 0 || numbers.Count == 0)
            {
                report.IsConsistent = false;
                report.RequiresGuess = true;
                report.DeadStart = true;
                return report;
            }

            var usedSlots = new HashSet<int>();
            var usedEntries = new HashSet<int>();
            var fixedDigits = new Dictionary<(int row, int col), char>();
            foreach (var anchor in anchors)
            {
                fixedDigits[(anchor.row, anchor.col)] = anchor.digit;
            }

            var unresolvedHistory = new List<int>();
            var candidateSamples = new List<int>();

            while (true)
            {
                var slotCandidates = BuildSlotCandidates(selectedSlots, numbers, usedSlots, usedEntries, fixedDigits);
                if (slotCandidates.Values.Any(c => c.Count == 0))
                {
                    report.IsConsistent = false;
                    report.RequiresGuess = true;
                    report.UnresolvedSlots = selectedSlots.Count - usedSlots.Count;
                    report.MeanCandidateCount = 0f;
                    report.MinCandidateCount = 0;
                    report.DeadStart = report.ForcedAssignments == 0;
                    return report;
                }

                if (slotCandidates.Count == 0)
                {
                    break;
                }

                foreach (var candidates in slotCandidates.Values)
                {
                    candidateSamples.Add(candidates.Count);
                }

                var forcedBySlot = slotCandidates
                    .Where(kv => kv.Value.Count == 1)
                    .Select(kv => (slotIndex: kv.Key, entryIndex: kv.Value[0]))
                    .ToList();

                var entryCandidates = BuildEntryCandidates(selectedSlots, numbers, usedSlots, usedEntries, fixedDigits);
                if (entryCandidates.Values.Any(c => c.Count == 0))
                {
                    report.IsConsistent = false;
                    report.RequiresGuess = true;
                    report.UnresolvedSlots = selectedSlots.Count - usedSlots.Count;
                    report.MeanCandidateCount = 0f;
                    report.MinCandidateCount = 0;
                    report.DeadStart = report.ForcedAssignments == 0;
                    return report;
                }

                var forcedByEntry = entryCandidates
                    .Where(kv => kv.Value.Count == 1)
                    .Select(kv => (slotIndex: kv.Value[0], entryIndex: kv.Key))
                    .ToList();

                var forced = forcedBySlot
                    .Concat(forcedByEntry)
                    .Distinct()
                    .ToList();

                if (forced.Count == 0)
                {
                    break;
                }

                unresolvedHistory.Add(selectedSlots.Count - usedSlots.Count);
                for (var i = 0; i < forced.Count; i++)
                {
                    var assignment = forced[i];
                    if (usedSlots.Contains(assignment.slotIndex) || usedEntries.Contains(assignment.entryIndex))
                    {
                        continue;
                    }

                    if (!TryAssign(selectedSlots[assignment.slotIndex], numbers[assignment.entryIndex].value, fixedDigits))
                    {
                        report.IsConsistent = false;
                        report.RequiresGuess = true;
                        report.UnresolvedSlots = selectedSlots.Count - usedSlots.Count;
                        report.MeanCandidateCount = 0f;
                        report.MinCandidateCount = 0;
                        report.DeadStart = report.ForcedAssignments == 0;
                        return report;
                    }

                    usedSlots.Add(assignment.slotIndex);
                    usedEntries.Add(assignment.entryIndex);
                    report.ForcedAssignments++;
                }
            }

            report.UnresolvedSlots = selectedSlots.Count - usedSlots.Count;
            report.RequiresGuess = report.UnresolvedSlots > 0;
            report.IsConsistent = true;
            report.DeadStart = report.ForcedAssignments == 0;
            report.MeanCandidateCount = candidateSamples.Count == 0 ? 0f : (float)candidateSamples.Average();
            report.MinCandidateCount = candidateSamples.Count == 0 ? 0 : candidateSamples.Min();
            report.FirstThreeProgress = ComputeFirstThreeProgress(unresolvedHistory, selectedSlots.Count, usedSlots.Count);
            return report;
        }

        private static Dictionary<int, List<int>> BuildSlotCandidates(
            IReadOnlyList<Slot> slots,
            IReadOnlyList<NumberEntry> numbers,
            HashSet<int> usedSlots,
            HashSet<int> usedEntries,
            IReadOnlyDictionary<(int row, int col), char> fixedDigits)
        {
            var byLength = numbers
                .Select((entry, index) => (entry, index))
                .GroupBy(x => x.entry.value.Length)
                .ToDictionary(g => g.Key, g => g.Select(x => x.index).ToList());

            var candidates = new Dictionary<int, List<int>>();
            for (var s = 0; s < slots.Count; s++)
            {
                if (usedSlots.Contains(s))
                {
                    continue;
                }

                var slot = slots[s];
                if (!byLength.TryGetValue(slot.Length, out var pool))
                {
                    candidates[s] = new List<int>();
                    continue;
                }

                var compatible = pool
                    .Where(index => !usedEntries.Contains(index) && IsValueCompatible(slot, numbers[index].value, fixedDigits))
                    .ToList();
                candidates[s] = compatible;
            }

            return candidates;
        }

        private static Dictionary<int, List<int>> BuildEntryCandidates(
            IReadOnlyList<Slot> slots,
            IReadOnlyList<NumberEntry> numbers,
            HashSet<int> usedSlots,
            HashSet<int> usedEntries,
            IReadOnlyDictionary<(int row, int col), char> fixedDigits)
        {
            var unresolvedSlotsByLength = slots
                .Select((slot, index) => (slot, index))
                .Where(x => !usedSlots.Contains(x.index))
                .GroupBy(x => x.slot.Length)
                .ToDictionary(g => g.Key, g => g.Select(x => x.index).ToList());

            var candidates = new Dictionary<int, List<int>>();
            for (var e = 0; e < numbers.Count; e++)
            {
                if (usedEntries.Contains(e))
                {
                    continue;
                }

                var value = numbers[e].value;
                if (!unresolvedSlotsByLength.TryGetValue(value.Length, out var possibleSlots))
                {
                    candidates[e] = new List<int>();
                    continue;
                }

                candidates[e] = possibleSlots
                    .Where(slotIndex => IsValueCompatible(slots[slotIndex], value, fixedDigits))
                    .ToList();
            }

            return candidates;
        }

        private static bool TryAssign(Slot slot, string value, IDictionary<(int row, int col), char> fixedDigits)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                var key = (row, col);
                if (fixedDigits.TryGetValue(key, out var digit) && digit != value[i])
                {
                    return false;
                }
            }

            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                fixedDigits[(row, col)] = value[i];
            }

            return true;
        }

        private static bool IsValueCompatible(Slot slot, string value, IReadOnlyDictionary<(int row, int col), char> fixedDigits)
        {
            for (var i = 0; i < slot.Length; i++)
            {
                var row = slot.Row + (slot.IsHorizontal ? 0 : i);
                var col = slot.Col + (slot.IsHorizontal ? i : 0);
                if (fixedDigits.TryGetValue((row, col), out var digit) && digit != value[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static float ComputeFirstThreeProgress(IReadOnlyList<int> unresolvedHistory, int totalSlots, int resolvedSlots)
        {
            if (totalSlots <= 0)
            {
                return 0f;
            }

            if (unresolvedHistory.Count == 0)
            {
                return resolvedSlots / (float)totalSlots;
            }

            var initial = unresolvedHistory[0];
            var snapshotIndex = unresolvedHistory.Count >= 3 ? 2 : unresolvedHistory.Count - 1;
            var after = unresolvedHistory[snapshotIndex];
            return Clamp01((initial - after) / (float)totalSlots);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
            {
                return 0f;
            }

            if (value > 1f)
            {
                return 1f;
            }

            return value;
        }
    }
}
