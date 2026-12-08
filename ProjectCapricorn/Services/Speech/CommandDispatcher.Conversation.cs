using System.Collections.Frozen;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly FrozenSet<string> BelovedAliases =
        FreezeSet("любимая", "моя любимая", "ты любимая", "ты моя любимая", "самая любимая", "ты самая любимая", "любимая капри", "моя любимая капри", "капри любимая", "любимая моя", "beloved", "my beloved");

    private static readonly FrozenSet<string> LoveDeclarationAliases =
        FreezeSet("я тебя люблю", "люблю тебя", "я люблю тебя", "люблю", "я тебя обожаю", "обожаю тебя", "ты мне нравишься", "нравишься мне", "я тебя люблю капри", "i love you", "love you");

    private static readonly FrozenSet<string> ComplimentAliases =
        FreezeSet(
            "красивая", "ты красивая", "самая красивая", "ты самая красивая", "красивая капри",
            "милая", "ты милая", "милашка", "ты милашка",
            "умница", "ты умница", "молодец", "ты молодец",
            "хорошая", "ты хорошая", "хорошая девочка", "ты хорошая девочка",
            "лучшая", "ты лучшая", "самая лучшая", "ты самая лучшая",
            "прекрасная", "ты прекрасная", "чудесная", "ты чудесная",
            "beautiful", "cute");

    private static readonly FrozenSet<string> GreetingAliases =
        FreezeSet("привет", "здравствуй", "здравствуйте", "привет капри", "добрый день", "доброе утро", "добрый вечер", "хай", "hello", "hi", "hey");

    private static readonly FrozenSet<string> HowAreYouAliases =
        FreezeSet("как дела", "как ты", "как жизнь", "как поживаешь", "как настроение", "что нового", "how are you");

    private bool TryHandleConversationCommand(string cmd, out bool handled)
    {
        handled = true;

        string phrase;
        string header;
        string status;
        if (BelovedAliases.Contains(cmd))
        {
            phrase = CapriPhrases.Beloved;
            header = "[CAPRI//BELOVED]";
            status = "LOVED";
        }
        else if (LoveDeclarationAliases.Contains(cmd))
        {
            phrase = CapriPhrases.LoveDeclaration;
            header = "[CAPRI//LOVE]";
            status = "LOVE";
        }
        else if (ComplimentAliases.Contains(cmd))
        {
            phrase = CapriPhrases.Compliment;
            header = "[CAPRI//COMPLIMENT]";
            status = "BLUSH";
        }
        else if (HowAreYouAliases.Contains(cmd))
        {
            phrase = CapriPhrases.HowAreYou;
            header = "[CAPRI//STATUS]";
            status = "FINE";
        }
        else if (GreetingAliases.Contains(cmd))
        {
            phrase = CapriPhrases.Greeting;
            header = "[CAPRI//HELLO]";
            status = "HI";
        }
        else
        {
            return false;
        }

        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(phrase, header, status, 3);
        return true;
    }
}
