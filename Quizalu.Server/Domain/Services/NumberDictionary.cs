namespace Quizalu.Server.Domain.Services;

public static class NumberDictionary
{
    public static readonly Dictionary<string, string> numberWords = new()
    {
        { "один", "1" },
        {"одн","1"},
        { "два", "2" },
        {"двух", "2"},
        { "тр", "3" },
        { "четыр", "4" },
        { "пят", "5" },
        { "шест", "6" },
        { "сем", "7" },
        { "восем", "8" },
        { "девят", "9" },
        { "десят", "10" },
        { "перв", "1"},
        {"втор", "2"},
        {"трет", "3"},
        {"четверт", "4"},
        {"седьм", "7"},
        {"восьм", "8"},
        // Add more mappings as needed
    };
}