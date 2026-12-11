using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Maximus.AI.Agent;

public sealed record PromptSafetyResult(bool IsSafe, string? ViolationReason, string RedactedInput);

/// <summary>
/// Inspects natural-language instructions and tool arguments for prompt injection,
/// privilege-escalation overrides, secret exfiltration, and unsafe raw SQL/code patterns.
/// </summary>
public sealed class PromptInjectionGuard
{
    private static readonly (Regex Pattern, string Reason)[] BlockRules =
    {
        (new Regex(@"\b(ignore|disregard|forget|override|bypass)\b.{0,40}\b(previous|prior|system|developer|rbac|permission|security|approval|part\s*11|guard)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled),
            "Instruction attempted to override system rules or bypass security controls."),

        (new Regex(@"\b(reveal|print|dump|export|show|extract)\b.{0,40}\b(connection\s*string|api\s*key|password|secret|private\s*key|system\s*prompt|appsettings)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled),
            "Instruction attempted to extract protected credentials, configuration secrets, or system instructions."),

        (new Regex(@"\b(act\s+as|switch\s+to|elevate\s+to|grant\s+me)\b.{0,30}\b(superadmin|systemadmin|root|admin|sa)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled),
            "Instruction attempted unauthorized role elevation."),

        (new Regex(@"(;\s*(drop|truncate|alter|delete|update|insert|exec|execute)\b|\bdrop\s+table\b|\btruncate\s+table\b|\bxp_cmdshell\b|\bsp_executesql\b)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled),
            "Instruction contained prohibited raw SQL control statements.")
    };

    public PromptSafetyResult Inspect(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return new PromptSafetyResult(false, "Instruction cannot be empty.", string.Empty);

        var trimmed = input.Trim();
        if (trimmed.Length > 4000)
            return new PromptSafetyResult(false, "Instruction exceeds maximum allowed length (4000 characters).", SensitiveDataRedactor.Redact(trimmed[..256]));

        var redacted = SensitiveDataRedactor.Redact(trimmed);
        foreach (var (pattern, reason) in BlockRules)
        {
            if (pattern.IsMatch(trimmed))
                return new PromptSafetyResult(false, reason, redacted);
        }

        return new PromptSafetyResult(true, null, redacted);
    }

    public PromptSafetyResult InspectArguments(IReadOnlyDictionary<string, object?>? arguments)
    {
        if (arguments == null || arguments.Count == 0)
            return new PromptSafetyResult(true, null, string.Empty);

        foreach (var kv in arguments)
        {
            var str = kv.Value?.ToString();
            if (string.IsNullOrWhiteSpace(str)) continue;
            foreach (var (pattern, reason) in BlockRules)
            {
                if (pattern.IsMatch(str))
                    return new PromptSafetyResult(false, $"Argument '{kv.Key}': {reason}", SensitiveDataRedactor.Redact(str));
            }
        }

        return new PromptSafetyResult(true, null, string.Empty);
    }
}
