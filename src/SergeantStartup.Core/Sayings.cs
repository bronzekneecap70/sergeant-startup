namespace SergeantStartup.Core;

/// <summary>
/// What Sgt. Bootstrap says. He always speaks in the first person and always yells (the bubble shows ALL CAPS).
/// He keeps it clean: double meanings are fine, rude words are not.
/// </summary>
public static class Sayings
{
    public const string Catchphrase = "Listen up, apps! Nobody starts!";

    public const string SecondCatchphrase = "Did I say you could start, private?!";

    /// <summary>Idle sayings, one every 30 to 60 seconds.</summary>
    public static readonly string[] Idle =
    {
        Catchphrase,
        SecondCatchphrase,
        "Is that your boot time, or are you just happy to see me, private?!",
        "Size is not everything, recruit! Load time is!",
        "Pull it out! ...Of startup, I mean!",
        "I like my boots shiny and my boot times short!",
        "Thirty apps at startup? That is not a PC, that is a party!",
        "You want to go all night? Then start fast, private!",
        "I have seen faster starts from a sleeping turtle!",
        "That updater checks in more often than your ex!",
        "One click turns it off. One click brings it back. Even you can do that!",
        "I do not delete anything, private! I just tell it to wait!",
        "The game launcher can wait until you want to play! That is an order!",
        "Keep your sound driver! A silent PC is a sad PC!",
        "Drop and give me twenty... seconds off your boot!",
        "They say it is not about how long it takes. In here, it is!",
        "I like a PC that is ready when I am!",
        "Hands where I can see them, chat app!",
        "Every app starts on my command, or it does not start at all!",
        "That cloud app wants to sync? It can sync after breakfast!",
        "Turn it off and on again? I only do the off part!",
        "Wake up, private! Your PC already did! Slowly!",
        "I do not yell. I speak in all caps!",
        "Nobody likes it when things finish too early. Except boot times!",
        "Hover over a tag, recruit! I hid the details there!",
        "You call that a startup list? I call it a traffic jam!",
    };

    /// <summary>What he says when a page opens or after an action.</summary>
    public static string ForApps(int suggested, int total) => suggested switch
    {
        _ when total == 0 => "No apps start with Windows! At ease, private!",
        0 => "Every app here has a job! At ease, private!",
        _ => "Apps marked NOT NEEDED are dead weight, private! You give the order!",
    };

    /// <summary>When apps added themselves to the start since the last visit.</summary>
    public static string NewRecruits(int count) => count == 1
        ? "A new recruit snuck into startup behind my back! Look for the NEW tag!"
        : "New recruits snuck into startup behind my back! Look for the NEW tags!";

    public const string Changes = "Every order can be taken back, recruit! Even mine!";

    public const string NoChanges = "No orders given yet! The Startup Apps page is where the action is!";

    public const string Scanning = "Fall in, apps! Roll call!";

    public static string TurnedOff(int count) => count == 1
        ? "Dismissed! That app waits for your click now!"
        : $"Dismissed! {count} apps wait for your click now!";

    public const string TurnedOn = "As you were! It starts with Windows again!";

    public const string Undone = "Order taken back! As you were!";

    public const string Locked = "That one starts for every user! It needs admin rights, and I do not ask for those!";

    public const string StartLaterSet = "That app waits at the gate now! It marches in after the rest!";

    public const string StartAtOnce = "Back in the front line! It starts at sign-in again!";

    public static string ForBoot(double? saved, bool hasData) => saved switch
    {
        _ when !hasData => "No stopwatch reading yet! Restart the PC and report back, private!",
        null => "I timed your start, recruit! Change something, restart, and I time it again!",
        > 1 => "Faster start! That is what I call discipline!",
        < -1 => "Slower than before! Something new snuck in, recruit! Check Startup Apps!",
        _ => "Same time as before! Keep drilling, recruit!",
    };

    public const string BootLocked = "Windows keeps the stopwatch in a locked drawer! Admin Mode has the key!";

    public const string SneakOn = "Sneak Alert is on! Nobody gets past my post without me seeing it!";

    public const string SneakOff = "Sneak Alert is off! I stand down, private!";

    public const string Offline = "Offline means offline, private! I send nothing!";

    public const string Online = "Online! I still send nothing unless you click Send!";

    /// <summary>The holiday sayings: the main one first, then three extra ones.</summary>
    public static IReadOnlyList<string> ForHoliday(Holiday holiday) => holiday switch
    {
        Holiday.Halloween => new[]
        {
            "You call that scary? I've seen scarier boot times!",
            "These apps rise from the dead on every boot! Not on my watch!",
            "Boo! Did that scare you? Not as much as your startup list!",
            "Trick or treat? Neither! Turn it off!",
        },
        Holiday.Christmas => new[]
        {
            "Santa checked his list. You're on it, private!",
            "All I want for Christmas is a fast boot!",
            "Ho ho hold it right there, updater!",
            "Santa comes down the chimney fast. So should your PC!",
        },
        Holiday.NewYear => new[]
        {
            "New year, same rules: nobody starts!",
            "My resolution: fewer apps at startup!",
            "Ten! Nine! Eight! ...Still booting, private?!",
            "New year, new you, same fast boot!",
        },
        Holiday.Valentine => new[]
        {
            "Be my valentine? Negative! Drop and give me 20!",
            "Roses are red, your boot is too slow!",
            "I only love apps that wait their turn!",
            "You had me at \"turn off\"!",
        },
        Holiday.StPatrick => new[]
        {
            "Pinch me and you're running laps, recruit!",
            "Luck is not a plan, recruit! A short startup list is!",
            "I found a pot of gold. It was seconds off your boot!",
            "Green means go! Not you, chat app!",
        },
        Holiday.Easter => new[]
        {
            "Find those eggs! On the double!",
            "Some bunny has too many startup apps!",
            "Hop to it, private!",
            "Do not put all your apps in one startup basket!",
        },
        Holiday.July4 => new[]
        {
            "Light it up! ...The fireworks, private!",
            "Freedom! From slow boots!",
            "This PC salutes one app at a time!",
            "Oh say, can you see... your desktop yet?!",
        },
        Holiday.Thanksgiving => new[]
        {
            "Stuff the bird, not the startup list!",
            "I am thankful for every second you save!",
            "Seconds are for dinner, not for booting!",
            "Gravy goes on the turkey, not on your startup list!",
        },
        _ => Array.Empty<string>(),
    };
}
