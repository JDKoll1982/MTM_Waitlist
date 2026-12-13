using System.Text;

namespace MTM_Database_Deployment.Services;

/// <summary>
/// Splits a MySQL script file into individual statements, honouring the client-side
/// DELIMITER directive so procedure/trigger bodies survive intact.
/// </summary>
public static class ServiceSqlScriptParser
{
    public static IReadOnlyList<string> SplitStatements(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
        {
            return Array.Empty<string>();
        }

        return new Splitter(script).Run();
    }

    /// <summary>
    /// The cursor, quote state, delimiter and buffer for one script, so each scanning rule is its own step.
    /// </summary>
    private sealed class Splitter
    {
        private readonly string _script;
        private readonly List<string> _statements = new();
        private readonly StringBuilder _current = new();
        private string _delimiter = ";";
        private int _index;
        private bool _inSingleQuote;
        private bool _inDoubleQuote;
        private bool _inBacktick;
        private bool _inLineComment;
        private bool _inBlockComment;
        private int _bodyDepth;

        public Splitter(string script) => _script = script;

        public IReadOnlyList<string> Run()
        {
            while (_index < _script.Length)
            {
                if (_inLineComment)
                {
                    AppendLineCommentCharacter();
                    continue;
                }

                if (_inBlockComment)
                {
                    AppendBlockCommentCharacter();
                    continue;
                }

                if (!_inSingleQuote && !_inDoubleQuote && !_inBacktick && HandleUnquoted())
                {
                    continue;
                }

                if (HandleQuoteOrEscape())
                {
                    continue;
                }

                _current.Append(_script[_index]);
                _index++;
            }

            Flush();
            return _statements;
        }

        /// <summary>Handles one character outside every quote, answering whether it was consumed.</summary>
        private bool HandleUnquoted()
        {
            var character = _script[_index];

            if (character == '#' || StartsDashComment())
            {
                _inLineComment = true;
                if (character == '#')
                {
                    _current.Append(character);
                    _index++;
                }
                else
                {
                    _current.Append("--");
                    _index += 2;
                }

                return true;
            }

            if (StartsBlockComment())
            {
                _inBlockComment = true;
                _current.Append("/*");
                _index += 2;
                return true;
            }

            if (TryHandleDelimiterDirective())
            {
                return true;
            }

            if (char.IsLetter(character) || character == '_')
            {
                HandleWord();
                return true;
            }

            if (_bodyDepth == 0 && MatchesDelimiter())
            {
                _index += _delimiter.Length;
                Flush();
                return true;
            }

            return false;
        }

        /// <summary>Handles a quote toggle or an escaped character, answering whether it was consumed.</summary>
        private bool HandleQuoteOrEscape()
        {
            var character = _script[_index];

            if (character == '\'' && !_inDoubleQuote && !_inBacktick)
            {
                _inSingleQuote = !_inSingleQuote;
                AppendAndAdvance();
                return true;
            }

            if (character == '"' && !_inSingleQuote && !_inBacktick)
            {
                _inDoubleQuote = !_inDoubleQuote;
                AppendAndAdvance();
                return true;
            }

            if (character == '`' && !_inSingleQuote && !_inDoubleQuote)
            {
                _inBacktick = !_inBacktick;
                AppendAndAdvance();
                return true;
            }

            if (character == '\\' && (_inSingleQuote || _inDoubleQuote))
            {
                AppendAndAdvance();
                if (_index < _script.Length)
                {
                    _current.Append(_script[_index]);
                    _index++;
                }

                return true;
            }

            return false;
        }

        private void AppendLineCommentCharacter()
        {
            var character = _script[_index];
            _current.Append(character);
            if (character == '\n')
            {
                _inLineComment = false;
            }

            _index++;
        }

        private void AppendBlockCommentCharacter()
        {
            var character = _script[_index];
            _current.Append(character);

            if (character == '*' && _index + 1 < _script.Length && _script[_index + 1] == '/')
            {
                _current.Append('/');
                _index += 2;
                _inBlockComment = false;
                return;
            }

            _index++;
        }

        private bool StartsDashComment()
            => _script[_index] == '-'
                && _index + 1 < _script.Length
                && _script[_index + 1] == '-'
                && (_index + 2 >= _script.Length || char.IsWhiteSpace(_script[_index + 2]));

        private bool StartsBlockComment()
            => _script[_index] == '/' && _index + 1 < _script.Length && _script[_index + 1] == '*';

        private bool MatchesDelimiter()
            => string.CompareOrdinal(_script, _index, _delimiter, 0, _delimiter.Length) == 0;

        private void AppendAndAdvance()
        {
            _current.Append(_script[_index]);
            _index++;
        }

        /// <summary>Consumes a DELIMITER line at the start of a line, answering whether one was there.</summary>
        private bool TryHandleDelimiterDirective()
        {
            if (!IsLineStart(_script, _index))
            {
                return false;
            }

            var lineEnd = _script.IndexOf('\n', _index);
            var line = lineEnd < 0 ? _script[_index..] : _script[_index..lineEnd];
            var trimmedLine = line.Trim();

            if (!trimmedLine.StartsWith("DELIMITER", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var token = trimmedLine["DELIMITER".Length..].Trim();
            Flush();
            if (token.Length > 0)
            {
                _delimiter = token;
            }

            _index = lineEnd < 0 ? _script.Length : lineEnd + 1;
            return true;
        }

        /// <summary>Consumes one word, counting BEGIN and END so an unwrapped compound body stays one statement.</summary>
        private void HandleWord()
        {
            var wordEnd = _index;
            while (wordEnd < _script.Length && (char.IsLetterOrDigit(_script[wordEnd]) || _script[wordEnd] == '_'))
            {
                wordEnd++;
            }

            var word = _script[_index..wordEnd];

            if (string.Equals(word, "BEGIN", StringComparison.OrdinalIgnoreCase))
            {
                _bodyDepth++;
            }
            else if (string.Equals(word, "END", StringComparison.OrdinalIgnoreCase)
                && !FollowsControlKeyword(_script, wordEnd))
            {
                // END IF / END LOOP / END WHILE / END CASE / END REPEAT close a control block, not the body.
                _bodyDepth = Math.Max(0, _bodyDepth - 1);
            }

            _current.Append(word);
            _index = wordEnd;
        }

        private void Flush()
        {
            var statement = _current.ToString().Trim();
            _current.Clear();
            if (string.IsNullOrWhiteSpace(statement))
            {
                return;
            }

            if (statement.All(character => char.IsWhiteSpace(character) || character == ';'))
            {
                return;
            }

            // A buffer holding nothing but comments is the file's header, not a command. Sending it would be a
            // statement the server has to answer for no reason, and it hides the drop that follows it.
            if (IsOnlyComments(statement))
            {
                return;
            }

            _statements.Add(statement);
        }
    }
    /// <summary>
    /// Whether a buffer holds nothing but comments, so it is a file header rather than a command.
    /// </summary>
    /// <remarks>
    /// Scanned rather than pattern-matched: a header routinely quotes code inside its comments, so a `/*` that
    /// appears inside a `--` line must not be treated as the start of a block.
    /// </remarks>
    private static bool IsOnlyComments(string statement)
    {
        var index = 0;
        while (index < statement.Length)
        {
            var character = statement[index];
            if (char.IsWhiteSpace(character) || character == ';')
            {
                index++;
                continue;
            }

            if (character == '#'
                || (character == '-' && index + 1 < statement.Length && statement[index + 1] == '-'))
            {
                index = SkipToLineEnd(statement, index);
                continue;
            }

            if (character == '/' && index + 1 < statement.Length && statement[index + 1] == '*')
            {
                index = SkipBlockComment(statement, index);
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>Answers the index of the newline that ends the line starting at <paramref name="index"/>.</summary>
    private static int SkipToLineEnd(string statement, int index)
    {
        while (index < statement.Length && statement[index] != '\n')
        {
            index++;
        }

        return index;
    }

    /// <summary>Answers the index just past the block comment opening at <paramref name="index"/>.</summary>
    private static int SkipBlockComment(string statement, int index)
    {
        var close = statement.IndexOf("*/", index + 2, StringComparison.Ordinal);
        return close < 0 ? statement.Length : close + 2;
    }

    /// <summary>
    /// Whether the word following <paramref name="index"/> closes a control block rather than a body.
    /// </summary>
    /// <remarks>
    /// <c>END IF</c>, <c>END LOOP</c>, <c>END WHILE</c>, <c>END CASE</c>, <c>END REPEAT</c> and <c>END FOR</c> close
    /// the construct they belong to. Only a bare <c>END</c> closes the routine body the depth is counting.
    /// </remarks>
    private static bool FollowsControlKeyword(string script, int index)
    {
        var cursor = index;
        while (cursor < script.Length && char.IsWhiteSpace(script[cursor]))
        {
            cursor++;
        }

        foreach (var keyword in s_controlKeywords)
        {
            if (cursor + keyword.Length <= script.Length
                && string.Compare(script, cursor, keyword, 0, keyword.Length, ignoreCase: true, culture: null) == 0
                && (cursor + keyword.Length == script.Length
                    || !char.IsLetterOrDigit(script[cursor + keyword.Length])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The words that make an <c>END</c> belong to a control block.</summary>
    private static readonly string[] s_controlKeywords = ["IF", "LOOP", "WHILE", "CASE", "REPEAT", "FOR"];

    private static bool IsLineStart(string script, int index)    {
        for (var position = index - 1; position >= 0; position--)
        {
            var character = script[position];
            if (character == '\n')
            {
                return true;
            }

            if (!char.IsWhiteSpace(character))
            {
                return false;
            }
        }

        return true;
    }
}
