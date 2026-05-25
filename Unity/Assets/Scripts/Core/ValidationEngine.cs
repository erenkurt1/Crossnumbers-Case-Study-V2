using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Crossnumbers.Data;

namespace Crossnumbers.Core
{
    public sealed class ValidationEngine
    {
        private static readonly Regex CellTokenRegex = new(@"\{([A-Za-z0-9_]+)\}", RegexOptions.Compiled);

        public BoardValidationSummary ValidateBoard(PuzzleLevelDefinition level, IReadOnlyDictionary<string, int> cellValues)
        {
            var equationResults = new List<EquationValidationResult>(level.equations.Length);
            var allComplete = true;
            var allValid = true;

            foreach (var equation in level.equations)
            {
                var result = ValidateEquation(equation, cellValues);
                equationResults.Add(result);
                if (result.Status == EquationStatus.Incomplete) { allComplete = false; allValid = false; continue; }
                if (result.Status == EquationStatus.Invalid) allValid = false;
            }

            return new BoardValidationSummary(allComplete, allValid, equationResults);
        }

        public EquationValidationResult ValidateEquation(EquationDefinition equation, IReadOnlyDictionary<string, int> cellValues)
        {
            var missingToken = false;
            var expression = CellTokenRegex.Replace(equation.expression, match =>
            {
                var token = match.Groups[1].Value;
                if (!cellValues.TryGetValue(token, out var value)) { missingToken = true; return match.Value; }
                return value.ToString();
            });

            if (missingToken) return new EquationValidationResult(equation.id, EquationStatus.Incomplete, null);
            if (!TryEvaluateBalancedExpression(expression, out var residual)) return new EquationValidationResult(equation.id, EquationStatus.Invalid, null);
            var isBalanced = Math.Abs(residual) <= 1e-6;
            return new EquationValidationResult(equation.id, isBalanced ? EquationStatus.Valid : EquationStatus.Invalid, residual);
        }

        private static bool TryEvaluateBalancedExpression(string expression, out double residual)
        {
            residual = 0d;
            var parts = expression.Split('=');
            if (parts.Length != 2) return false;
            if (!ExpressionEvaluator.TryEvaluate(parts[0], out var left)) return false;
            if (!ExpressionEvaluator.TryEvaluate(parts[1], out var right)) return false;
            residual = left - right;
            return true;
        }
    }
}
