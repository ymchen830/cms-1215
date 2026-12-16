namespace CMS.API.Infrastructure;

/// <summary>
/// Password complexity rule: at least <see cref="MinLength"/> characters, and at least 3 of the 4 character
/// classes: uppercase (A-Z), lowercase (a-z), digit (0-9), symbol (any other non-whitespace character).
/// The Angular client checks the same rule (features/profile/password-policy.ts).
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MinClasses = 3;

    public const string ComplexityMessage =
        "密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號 " +
        "(Password must be at least 8 characters and contain at least 3 of the 4 classes: uppercase / lowercase / digit / symbol.)";

    public static bool IsComplexEnough(string? password) =>
        password is not null && password.Length >= MinLength && CountClasses(password) >= MinClasses;

    public static int CountClasses(string password)
    {
        bool upper = false, lower = false, digit = false, symbol = false;
        foreach (var c in password)
        {
            if (c is >= 'A' and <= 'Z') upper = true;
            else if (c is >= 'a' and <= 'z') lower = true;
            else if (c is >= '0' and <= '9') digit = true;
            else if (!char.IsWhiteSpace(c) && !char.IsLetterOrDigit(c)) symbol = true;
        }

        return (upper ? 1 : 0) + (lower ? 1 : 0) + (digit ? 1 : 0) + (symbol ? 1 : 0);
    }
}
