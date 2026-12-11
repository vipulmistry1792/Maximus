using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Maximus.Reporting.Engine.Data
{
    public sealed class SqlValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }

        public static SqlValidationResult Ok() => new SqlValidationResult { IsValid = true };
        public static SqlValidationResult Fail(string message) => new SqlValidationResult { IsValid = false, ErrorMessage = message };
    }

    /// <summary>
    /// Enforces read-only SELECT / WITH CTE queries on customer-configured SQL datasources.
    /// Rejects DDL/DML, stacked statements, and unsafe stored-procedure calls.
    /// </summary>
    public static class ReadOnlySqlValidator
    {
        private static readonly Regex ForbiddenKeywords = new(
            @"\b(INSERT|UPDATE|DELETE|DROP|ALTER|CREATE|TRUNCATE|MERGE|EXEC|EXECUTE|GRANT|REVOKE|DENY|BACKUP|RESTORE|DBCC|SHUTDOWN|RECONFIGURE|OPENROWSET|OPENDATASOURCE|BULK)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SelectIntoPattern = new(
            @"\bSELECT\b[\s\S]*?\bINTO\b\s+(?!@)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex DangerousPrefixPattern = new(
            @"\b(xp_|sp_configure|sp_OACreate|sp_cmdshell|sp_addlogin)\w*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static SqlValidationResult Validate(string? sql, bool allowWinCcReadTagsProc = false)
        {
            if (string.IsNullOrWhiteSpace(sql))
                return SqlValidationResult.Fail("SQL query cannot be empty.");

            var stripped = StripCommentsAndStringLiterals(sql!);
            var trimmed = stripped.Trim();

            // Allow a single trailing semicolon, forbid stacked statements.
            if (trimmed.EndsWith(";"))
                trimmed = trimmed.Substring(0, trimmed.Length - 1).TrimEnd();

            if (trimmed.Contains(";"))
                return SqlValidationResult.Fail("Stacked SQL statements (multiple ';') are not allowed.");

            if (allowWinCcReadTagsProc &&
                Regex.IsMatch(trimmed, @"^\s*(EXEC|EXECUTE)\s+(dbo\.)?CC_SP_ReadTags\b", RegexOptions.IgnoreCase))
            {
                return SqlValidationResult.Ok();
            }

            if (!Regex.IsMatch(trimmed, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase))
                return SqlValidationResult.Fail("Only read-only SELECT or WITH CTE queries are permitted.");

            var kwMatch = ForbiddenKeywords.Match(trimmed);
            if (kwMatch.Success)
                return SqlValidationResult.Fail($"Forbidden SQL keyword '{kwMatch.Value.ToUpperInvariant()}' is not allowed in read-only queries.");

            if (SelectIntoPattern.IsMatch(trimmed))
                return SqlValidationResult.Fail("SELECT ... INTO is not allowed in read-only queries.");

            var dangerous = DangerousPrefixPattern.Match(trimmed);
            if (dangerous.Success)
                return SqlValidationResult.Fail($"System procedure '{dangerous.Value}' is not allowed.");

            return SqlValidationResult.Ok();
        }

        private static string StripCommentsAndStringLiterals(string sql)
        {
            var sb = new StringBuilder(sql.Length);
            bool inSingleQuote = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < sql.Length; i++)
            {
                char c = sql[i];
                char next = i + 1 < sql.Length ? sql[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\r' || c == '\n')
                    {
                        inLineComment = false;
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append(' ');
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        sb.Append("  ");
                        i++;
                    }
                    else
                    {
                        sb.Append(' ');
                    }
                    continue;
                }

                if (inSingleQuote)
                {
                    if (c == '\'' && next == '\'')
                    {
                        sb.Append("  ");
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inSingleQuote = false;
                        sb.Append(' ');
                    }
                    else
                    {
                        sb.Append(' ');
                    }
                    continue;
                }

                if (c == '-' && next == '-')
                {
                    inLineComment = true;
                    sb.Append("  ");
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    sb.Append("  ");
                    i++;
                    continue;
                }

                if (c == '\'')
                {
                    inSingleQuote = true;
                    sb.Append(' ');
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }
    }
}
