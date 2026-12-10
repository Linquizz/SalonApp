namespace SalonApp.Models;

public static class NameRules
{
    public const string Pattern = @"^[\p{L}][\p{L}\s\-']*$";
    public const string Error = "Допустимы только буквы, пробел и дефис";
}
