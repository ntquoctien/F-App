using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Meowdoku.Generation
{
    public sealed class CalibrationCsvParseResult
    {
        public CalibrationLabelSet Labels { get; }
        public IReadOnlyList<string> Errors { get; }
        public bool IsValid => Errors.Count == 0;

        public CalibrationCsvParseResult(
            CalibrationLabelSet labels,
            IEnumerable<string> errors)
        {
            Labels = labels;
            Errors = errors.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        }
    }

    public static class DifficultyV3CalibrationCsv
    {
        public static string PairwiseTemplate(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var builder = new StringBuilder();
            builder.AppendLine("first_record_id,second_record_id,harder_record_id,source,rater_id");
            var ordered = Ordered(records).ToArray();
            for (var i = 0; i + 1 < ordered.Length; i += 2)
                Append(builder, ordered[i].RecordId, ordered[i + 1].RecordId,
                    string.Empty, "Designer", string.Empty);
            return builder.ToString();
        }

        public static string BoundaryTemplate(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var builder = new StringBuilder();
            builder.AppendLine("record_id,perceived_class,source,rater_id");
            foreach (var record in Ordered(records))
                Append(builder, record.RecordId, string.Empty, "Designer", string.Empty);
            return builder.ToString();
        }

        public static string OutcomeTemplate(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var builder = new StringBuilder();
            builder.AppendLine("record_id,source,rater_id,solve_time_seconds,wrong_placements,hints_used,completed,abandoned,subjective_difficulty_1_to_5");
            foreach (var record in Ordered(records))
                Append(builder, record.RecordId, "Player", string.Empty,
                    string.Empty, string.Empty, string.Empty, string.Empty,
                    string.Empty, string.Empty);
            return builder.ToString();
        }

        public static CalibrationCsvParseResult Parse(
            string pairwiseCsv,
            string boundaryCsv,
            string outcomeCsv = null)
        {
            var errors = new List<string>();
            var pairwise = new List<PairwiseDifficultyLabel>();
            var boundary = new List<DifficultyBoundaryLabel>();
            var outcomes = new List<PlaytestOutcome>();

            ParseRows(pairwiseCsv, 5, "pairwise", errors, (row, line) =>
            {
                if (!TryEnum(row[3], out CalibrationLabelSource source))
                    errors.Add($"pairwise line {line}: invalid source '{row[3]}'.");
                else pairwise.Add(new PairwiseDifficultyLabel(
                    row[0], row[1], row[2], source, row[4]));
            });
            ParseRows(boundaryCsv, 4, "boundary", errors, (row, line) =>
            {
                if (!TryEnum(row[1], out PerceivedDifficultyClass difficultyClass))
                    errors.Add($"boundary line {line}: invalid class '{row[1]}'.");
                else if (!TryEnum(row[2], out CalibrationLabelSource source))
                    errors.Add($"boundary line {line}: invalid source '{row[2]}'.");
                else boundary.Add(new DifficultyBoundaryLabel(
                    row[0], difficultyClass, source, row[3]));
            });
            if (!string.IsNullOrWhiteSpace(outcomeCsv))
                ParseRows(outcomeCsv, 9, "outcome", errors, (row, line) =>
                {
                    if (!TryEnum(row[1], out CalibrationLabelSource source))
                    {
                        errors.Add($"outcome line {line}: invalid source '{row[1]}'.");
                        return;
                    }
                    if (!TryNullableInt(row[3], out var seconds) ||
                        !TryNullableInt(row[4], out var wrong) ||
                        !TryNullableInt(row[5], out var hints) ||
                        !TryNullableBool(row[6], out var completed) ||
                        !TryNullableBool(row[7], out var abandoned) ||
                        !TryNullableInt(row[8], out var subjective))
                    {
                        errors.Add($"outcome line {line}: invalid optional value.");
                        return;
                    }
                    outcomes.Add(new PlaytestOutcome(
                        row[0], source, row[2], seconds, wrong, hints,
                        completed, abandoned, subjective));
                });
            return new CalibrationCsvParseResult(
                new CalibrationLabelSet(pairwise, boundary, outcomes), errors);
        }

        private static IEnumerable<DifficultyObservabilityRecord> Ordered(
            IEnumerable<DifficultyObservabilityRecord> records) =>
            (records ?? Array.Empty<DifficultyObservabilityRecord>())
            .Where(value => value != null && value.HumanComplexityAvailable)
            .OrderBy(value => value.BoardSize)
            .ThenBy(value => value.RecordId, StringComparer.Ordinal);

        private static void ParseRows(
            string csv,
            int expectedColumns,
            string name,
            ICollection<string> errors,
            Action<string[], int> consume)
        {
            if (string.IsNullOrWhiteSpace(csv)) return;
            var lines = csv.Replace("\r\n", "\n").Replace('\r', '\n')
                .Split(new[] { '\n' }, StringSplitOptions.None);
            for (var line = 1; line < lines.Length; line++)
            {
                if (string.IsNullOrWhiteSpace(lines[line])) continue;
                if (!TryParseLine(lines[line], out var values))
                {
                    errors.Add($"{name} line {line + 1}: malformed CSV.");
                    continue;
                }
                if (values.Length != expectedColumns)
                {
                    errors.Add($"{name} line {line + 1}: expected {expectedColumns} columns, found {values.Length}.");
                    continue;
                }
                consume(values, line + 1);
            }
        }

        private static bool TryParseLine(string line, out string[] values)
        {
            var result = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var character = line[i];
                if (character == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else quoted = !quoted;
                }
                else if (character == ',' && !quoted)
                {
                    result.Add(field.ToString());
                    field.Clear();
                }
                else field.Append(character);
            }
            if (quoted)
            {
                values = Array.Empty<string>();
                return false;
            }
            result.Add(field.ToString());
            values = result.ToArray();
            return true;
        }

        private static void Append(StringBuilder builder, params string[] values) =>
            builder.AppendLine(string.Join(",", values.Select(Escape)));

        private static string Escape(string value)
        {
            value ??= string.Empty;
            return value.Contains(',') || value.Contains('"') || value.Contains('\n')
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }

        private static bool TryEnum<T>(string value, out T result)
            where T : struct =>
            Enum.TryParse(value, true, out result) && Enum.IsDefined(typeof(T), result);

        private static bool TryNullableInt(string value, out int? result)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                result = null;
                return true;
            }
            if (int.TryParse(value, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var parsed))
            {
                result = parsed;
                return true;
            }
            result = null;
            return false;
        }

        private static bool TryNullableBool(string value, out bool? result)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                result = null;
                return true;
            }
            if (bool.TryParse(value, out var parsed))
            {
                result = parsed;
                return true;
            }
            result = null;
            return false;
        }
    }
}
