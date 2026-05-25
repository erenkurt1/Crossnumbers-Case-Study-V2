using System;
using System.Collections.Generic;
using System.Globalization;

namespace Crossnumbers.Core
{
    public static class ExpressionEvaluator
    {
        public static bool TryEvaluate(string expression, out double result)
        {
            result = 0d;
            if (string.IsNullOrWhiteSpace(expression)) return false;

            var outputQueue = new List<string>();
            var operatorStack = new Stack<string>();
            var tokens = Tokenize(expression);

            foreach (var token in tokens)
            {
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    outputQueue.Add(token);
                    continue;
                }

                if (token == "(")
                {
                    operatorStack.Push(token);
                    continue;
                }

                if (token == ")")
                {
                    while (operatorStack.Count > 0 && operatorStack.Peek() != "(") outputQueue.Add(operatorStack.Pop());
                    if (operatorStack.Count == 0 || operatorStack.Pop() != "(") return false;
                    continue;
                }

                if (!IsOperator(token)) return false;
                while (operatorStack.Count > 0 && IsOperator(operatorStack.Peek()) && Precedence(operatorStack.Peek()) >= Precedence(token))
                {
                    outputQueue.Add(operatorStack.Pop());
                }
                operatorStack.Push(token);
            }

            while (operatorStack.Count > 0)
            {
                var op = operatorStack.Pop();
                if (op == "(" || op == ")") return false;
                outputQueue.Add(op);
            }

            var valueStack = new Stack<double>();
            foreach (var token in outputQueue)
            {
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    valueStack.Push(number);
                    continue;
                }

                if (valueStack.Count < 2) return false;
                var right = valueStack.Pop();
                var left = valueStack.Pop();
                if (!TryApplyOperator(left, right, token, out var computed)) return false;
                valueStack.Push(computed);
            }

            if (valueStack.Count != 1) return false;
            result = valueStack.Pop();
            return true;
        }

        private static IEnumerable<string> Tokenize(string expression)
        {
            var i = 0;
            while (i < expression.Length)
            {
                var c = expression[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (char.IsDigit(c) || c == '.')
                {
                    var start = i++;
                    while (i < expression.Length && (char.IsDigit(expression[i]) || expression[i] == '.')) i++;
                    yield return expression.Substring(start, i - start);
                    continue;
                }

                if (IsUnaryMinus(expression, i))
                {
                    var start = i++;
                    while (i < expression.Length && (char.IsDigit(expression[i]) || expression[i] == '.')) i++;
                    yield return expression.Substring(start, i - start);
                    continue;
                }

                yield return c.ToString();
                i++;
            }
        }

        private static bool IsUnaryMinus(string expression, int index)
        {
            if (expression[index] != '-') return false;
            if (index + 1 >= expression.Length || (!char.IsDigit(expression[index + 1]) && expression[index + 1] != '.')) return false;
            if (index == 0) return true;
            var prev = expression[index - 1];
            return prev == '(' || IsOperator(prev.ToString());
        }

        private static bool IsOperator(string token) => token is "+" or "-" or "*" or "/";
        private static int Precedence(string op) => op is "*" or "/" ? 2 : 1;

        private static bool TryApplyOperator(double left, double right, string op, out double value)
        {
            value = 0d;
            switch (op)
            {
                case "+": value = left + right; return true;
                case "-": value = left - right; return true;
                case "*": value = left * right; return true;
                case "/":
                    if (Math.Abs(right) < 1e-7) return false;
                    value = left / right;
                    return true;
                default:
                    return false;
            }
        }
    }
}
