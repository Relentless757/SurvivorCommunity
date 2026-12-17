using System;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round PT2 (2026-12-17, play-test fixes part 2): where SC's messages show - the user's decision "Chat only": every message
    /// SC gives a player (ScCommunity.ShowLocal) goes to the chat window, as a system line with no sender, its sound played as
    /// the tooltip played it. Config/blocks.xml, block ConfigSurvivorCommunity, after NavWalls; commented there. A server sends
    /// its blocks.xml to every client it lets in, so in multiplayer the host's (or the dedicated server's) setting is everyone's.
    /// </summary>
    public static partial class ScConfig
    {
        /// <summary>SC's messages show in the chat window (true) or as the tooltip over the toolbelt, as before round PT2 (false).</summary>
        public static bool MessagesInChat = true;

        private static void ResetMessages()
        {
            MessagesInChat = true;
        }

        private static void ParseMessages(DynamicProperties p)
        {
            ParseBoolKey(p, "MessagesInChat", ref MessagesInChat);
        }

        /// <summary>The config line's messages part.</summary>
        private static string MessagesLine()
        {
            return "messagesInChat=" + (MessagesInChat ? "on (the chat window)" : "off (the tooltip)");
        }
    }
}
