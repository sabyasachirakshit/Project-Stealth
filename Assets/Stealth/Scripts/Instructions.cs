namespace ProjectStealth
{
    /// What every key does. Shown in the welcome screen and in the pause menu.
    public static class Instructions
    {
        public static readonly (string key, string what)[] Keys =
        {
            ("W A S D", "Walk"), ("Shift", "Run. Press once, press again to walk"), ("C", "Crouch. While running: slide"), ("Hold C", "Lie flat and crawl. Hardest to see"), ("Space", "Jump"),
            ("Caps Lock", "Focus: slow motion, your trigger stays fast"), ("Right mouse", "Aim"), ("Left mouse", "Fire"), ("R", "Reload"), ("1 to 6", "Choose a weapon"), ("Hold R", "Look at your weapon"), ("Hold F", "Silencer on or off"), ("X", "Laser on or off. Next to a body: drag it"),
            ("F", "Knife takedown. Press F again on the mark"), ("V", "Knock out a guard from behind"),
            ("E", "Use, open, climb, pick up, tie hands"), ("G", "Throw a grenade. Hold it: the fuse ticks and you see where it lands"), ("Middle mouse", "Put the pin back in"), ("T", "Throw a stone"), ("Q", "Whistle"), ("Left Ctrl", "Injection: heals you"),
            ("Left Alt", "Phone: your hacked cameras and sentry guns"), ("Left Alt + F", "Phone: change between cameras and sentry guns"), ("B", "Binoculars"), ("V", "Night vision"), ("B + T", "Thermal view"), ("M", "Map. Click to set a marker"), ("Tab", "Hide or show the objectives"), ("Esc", "Pause and settings")
        };

        public static readonly string[] Advice =
        {
            "Stay in the dark and stay low. The bar VISIBLE shows how well they see you.",
            "Lying flat hides you best, but you crawl slowly. C or Space gets you up again.",
            "A guard who has noticed you stays suspicious for a while, even when you hide.",
            "Hold the fire button after a sniper shot and you fly with the bullet.",
            "The cameras give you five seconds to get out of their picture. On Hard and Veteran only two.",
            "A badly hurt guard may give up. Tie his hands, or he runs for help.",
            "Do not destroy the computers of a main objective, and do not lose the helicopter."
        };
    }
}
