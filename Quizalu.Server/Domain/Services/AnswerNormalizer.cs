using System.Collections;
using Lucene.Net.Tartarus.Snowball.Ext;

namespace Quizalu.Server.Domain.Services;

public interface IAnswerNormalizerService
{
    string Normalize(string answer);
}

public class AnswerNormalizerService : IAnswerNormalizerService
{
    /// 1. Normalize answer (remove punctuation, lowercase, etc.) 
    /// 2. Lexical trim  (remove extra words, synonyms, etc.)
    /// Word must be in ru-RU dictionary, in standart form, without slang, etc.
    /// Ex.: трейлера -> трейлер, 
    /// 3. Numbers in answer should be converted to words and vice versa
    /// Ex.: один -> 1, два -> 2, три -> 3, первый -> 1-й или 1 (bounded by context)
    /// 4. Summing numbers in answer (if any) and replacing them with the sum 
    /// Ex.: 1000 900 60 4 -> 1964, but not шестой седьмой -> 6 7 -> 13 (not working yet)
    private readonly RussianStemmer _stemmer = new();
    public string Normalize(string answer)
    {
        // Implement normalization logic here
        string[] lexemes = Trimming(answer);
        lexemes = Stemming(lexemes);
        lexemes = ConvertNumbers(lexemes);
        lexemes = SumNumbers(lexemes);
        string normalizedAnswer = JoinLexemes(lexemes);
        return normalizedAnswer;
    }
    
    private string JoinLexemes(string[] lexemes)
    {
        return string.Join(" ", lexemes);
    }
    public string[] Trimming(string answer)
    {
        answer = answer.ToLowerInvariant().Replace('ё', 'е').Trim();
        answer = new string(answer.Select(c => !char.IsPunctuation(c) ? c : ' ').ToArray()) ?? "";

        var lex = answer.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return lex;
    }
    private string[] Stemming(string[] lexemes)
    {
        for(int i = 0; i < lexemes.Length; i++)
        {
            _stemmer.SetCurrent(lexemes[i]);
            if(_stemmer.Stem()) 
            {
                lexemes[i] = _stemmer.Current;
            }
        }
        return lexemes;
    }
    /// <summary>
    /// Converts words to numbers and vice versa in the given array of lexemes.
    /// 
    private string[] ConvertNumbers(string[] lexemes)
    {
        for(int i = 0; i < lexemes.Length; i++)
        {
            if (NumberDictionary.numberWords.ContainsKey(lexemes[i]))
            {
                lexemes[i] = NumberDictionary.numberWords[lexemes[i]];
            }
        }
        return lexemes;
    }

    private string[] SumNumbers(string[] lexemes)
    {
    //     int sum = 0;
    //     List<string> resultLexemes = new List<string>();

    //     foreach (var lexeme in lexemes)
    //     {
    //         if (int.TryParse(lexeme, out int number))
    //         {
    //             sum += number;
    //         }
    //         else
    //         {
    //             if (sum > 0)
    //             {
    //                 resultLexemes.Add(sum.ToString());
    //                 sum = 0; // Reset sum after adding to result
    //             }
    //             resultLexemes.Add(lexeme);
    //         }
    //     }
        
    //     if (sum > 0)
    //     {
    //         resultLexemes.Add(sum.ToString());
    //     }

        return lexemes;
    }
}