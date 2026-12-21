using System.Globalization;

namespace Flowline.Core.Search;

/// <summary>In-house recursive-descent calculator: + - * / % ^, parentheses, functions, constants.</summary>
public static class Calculator
{
    public static bool TryEvaluate(string input, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(input) || input.Length > 200) return false;
        var s = input.Replace('×', '*').Replace('÷', '/').Replace(',', '.').Replace(" ", "");
        // Must look like math: a digit plus an operator or function.
        if (!s.Any(char.IsDigit) && !s.Contains("pi")) return false;
        if (!s.Any(c => "+-*/^%(".Contains(c))) return false;
        try
        {
            var p = new Parser(s);
            result = p.ParseExpression();
            if (p.Pos != s.Length) return false;
            return !double.IsNaN(result) && !double.IsInfinity(result);
        }
        catch (FormatException) { return false; }
        catch (DivideByZeroException) { return false; }
    }

    public static string Format(double v) =>
        Math.Abs(v - Math.Round(v)) < 1e-10 && Math.Abs(v) < 1e15
            ? Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture)
            : v.ToString("#,0.##########", CultureInfo.InvariantCulture);

    private sealed class Parser(string s)
    {
        public int Pos;
        private int _depth;
        private char Peek => Pos < s.Length ? s[Pos] : '\0';

        public double ParseExpression()
        {
            if (++_depth > 64) throw new FormatException("too deep");
            var v = ParseTerm();
            while (Peek is '+' or '-')
            {
                var op = s[Pos++];
                var r = ParseTerm();
                v = op == '+' ? v + r : v - r;
            }
            _depth--;
            return v;
        }

        private double ParseTerm()
        {
            var v = ParseFactor();
            while (Peek is '*' or '/' or '%')
            {
                var op = s[Pos++];
                // "50%" at end or before operator = percent
                if (op == '%' && (Pos >= s.Length || "+-*/)".Contains(Peek))) { v /= 100; continue; }
                var r = ParseFactor();
                if (op == '/' && r == 0) throw new DivideByZeroException();
                v = op switch { '*' => v * r, '/' => v / r, _ => v % r };
            }
            return v;
        }

        private double ParseFactor()
        {
            var b = ParseUnary();
            if (Peek == '^') { Pos++; return Math.Pow(b, ParseFactor()); }
            return b;
        }

        private double ParseUnary()
        {
            if (Peek == '-') { Pos++; return -ParseUnary(); }
            if (Peek == '+') { Pos++; return ParseUnary(); }
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            if (Peek == '(')
            {
                Pos++;
                var v = ParseExpression();
                if (Peek != ')') throw new FormatException(")");
                Pos++;
                return v;
            }
            if (char.IsLetter(Peek))
            {
                var start = Pos;
                while (char.IsLetter(Peek)) Pos++;
                var name = s[start..Pos].ToLowerInvariant();
                if (name == "pi") return Math.PI;
                if (name == "e") return Math.E;
                if (Peek != '(') throw new FormatException(name);
                var arg = ParsePrimary();
                return name switch
                {
                    "sqrt" => Math.Sqrt(arg),
                    "sin" => Math.Sin(arg * Math.PI / 180),
                    "cos" => Math.Cos(arg * Math.PI / 180),
                    "tan" => Math.Tan(arg * Math.PI / 180),
                    "log" => Math.Log10(arg),
                    "ln" => Math.Log(arg),
                    "abs" => Math.Abs(arg),
                    _ => throw new FormatException(name)
                };
            }
            var st = Pos;
            while (char.IsDigit(Peek) || Peek == '.') Pos++;
            if (st == Pos) throw new FormatException("number");
            return double.Parse(s[st..Pos], CultureInfo.InvariantCulture);
        }
    }
}
