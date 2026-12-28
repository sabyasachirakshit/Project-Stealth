using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ProjectStealth
{
    public enum HackJob { Cameras, Sentry, Codes, Lights, Radar, Alarm, Tracker }

    /// A short Python program. Three lines in it matter, and each has two possible replacements.
    public class HackPuzzle
    {
        public class Line { public string text; public int goal = -1; public string note; public bool patched; }
        public class Goal { public string name, find, hint, done; public string[] options; public int right; public string[] wrong; public string result; }

        public readonly List<Line> lines = new List<Line>();
        public readonly Goal[] goals = new Goal[3];
        public readonly string file, server, intro;
        public readonly string[] start; // what the terminal says when the program runs again
        public int step;
        public bool Finished => step >= 3;

        public HackPuzzle(int seed, HackJob job)
        {
            var rng = new System.Random(seed);
            void L(string t, string note = null, int goal = -1) => lines.Add(new Line { text = t, note = note, goal = goal });
            void Gap() => L("");
            void Shuffle(List<System.Action> b) { for (int i = b.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (b[i], b[k]) = (b[k], b[i]); } }

            if (job == HackJob.Codes)
            {
                file = "launch_codes.py"; server = "HEADQUARTERS"; intro = "three lines keep the launch codes from you";
                start = new[] { "python3 launch_codes.py", "vault open", "codes saved on: your phone" };
                L("# launch_codes.py  -  this program keeps the missile codes", "A line that starts with # is only a note. Python skips it");
                L("from base import vault, hq_screen", "This only loads the vault");
                Gap();
                L("locked = True", null, 0);
                Gap();
                L("def read_codes():", "Right place! Now click the last line inside it");
                L("    codes = vault.open(\"missile\")", "This only takes the codes out. Look one line further");
                L("    return hide(codes)", null, 1);
                Gap();
                L("if locked:", "Close. This asks whether the vault is locked. Change the answer, further up");
                L("    vault.shut()", "This only shuts the vault");
                L("else:", "Otherwise: the part you want");
                L("    codes = read_codes()", "Close. This only starts the part above");
                L("    hq_screen.show(codes)", null, 2);
                goals[0] = Make(rng, "Unlock the vault", "The vault is LOCKED.\nClick the line that says  locked  and open it.", "click the line that begins with locked =", "The vault is open",
                    "locked = False", "locked = \"yes\"", "Yes still means locked");
                goals[1] = Make(rng, "Make the codes readable", "The program HIDES the codes before it gives them out.\nClick the line with  hide(...).", "click the line with hide( in it", "The codes come out in plain text",
                    "    return codes", "    return None", "None means nothing. You want the codes");
                goals[2] = Make(rng, "Send the codes to your phone", "The codes go to a SCREEN in this building.\nClick the line with  show(...).", "click the line with .show( in it", "The codes go to your phone",
                    "    your_phone.save(codes)", "    hq_screen.print(codes)", "Then they would lie in a printer here");
                return;
            }

            if (job == HackJob.Radar)
            {
                file = "air_defence.py"; server = "RADAR STATION"; intro = "three lines let the missiles shoot at everything that flies";
                start = new[] { "python3 air_defence.py", "radar: off", "launchers: hold fire" };
                L("# air_defence.py  -  this program watches the sky", "A line that starts with # is only a note. Python skips it");
                L("from base import radar, launchers", "This only loads the radar");
                Gap();
                L("radar_power = \"on\"", null, 0);
                Gap();
                L("def plane_found(plane):", "Right place! Now click the line inside it, just below");
                L("    launchers.fire(plane)", null, 1);
                Gap();
                L("while True:", "This only repeats everything for ever");
                L("    if radar_power == \"on\":", "This is only the question. Change the answer, further up");
                L("        for plane in radar.look():", "This only goes from one plane to the next");
                L("            plane_found(plane)", "Close. This starts the part above. Change the line inside that part");
                L("    report.send(\"headquarters\")", null, 2);
                goals[0] = Make(rng, "Switch the radar off", "The RADAR has its own switch.\nClick the line that says  radar_power  and switch it off.", "click the line that begins with radar_power =", "The dish stops turning",
                    "radar_power = \"off\"", "radar_power = \"standby\"", "Standby wakes up again by itself");
                goals[1] = Make(rng, "Stop the launchers", "When it finds a plane, it FIRES.\nClick the line with  launchers.fire(...).", "click the line with launchers.fire( in it", "Nobody shoots at your helicopter",
                    "    pass   # hold fire", "    launchers.fire(plane, 2)", "Now two missiles would fly instead of one");
                goals[2] = Make(rng, "Keep it quiet", "Every minute it REPORTS to headquarters.\nClick the line with  report.send(...).", "click the line with report.send( in it", "Headquarters thinks all is well",
                    "    report.send(\"all is well\")", "    report.send(\"radar is off!\")", "Then they would come and look at once");
                return;
            }

            if (job == HackJob.Alarm)
            {
                file = "alarm_system.py"; server = "ALARM CENTRE"; intro = "three lines decide whether the siren screams";
                start = new[] { "python3 alarm_system.py", "alarm: not ready", "siren: silent   towers: off" };
                L("# alarm_system.py  -  this program runs the siren", "A line that starts with # is only a note. Python skips it");
                L("from base import siren, towers", "This only loads the siren and the towers");
                Gap();
                L("alarm_ready = True", null, 0);
                Gap();
                L("def button_pressed():", "Right place! Now click the line inside it, just below");
                L("    siren.start()", null, 1);
                Gap();
                L("while True:", "This only repeats everything for ever");
                L("    for tower in towers:", "This only goes from one tower to the next");
                L("        if tower.button_down() and alarm_ready:", "This is only the question. Change the answer, further up");
                L("            button_pressed()", "Close. This starts the part above. Change the line inside that part");
                L("        tower.power(\"on\")", null, 2);
                goals[0] = Make(rng, "Tell the alarm to sleep", "The alarm asks itself: am I READY?\nClick the line that says  alarm_ready.", "click the line that begins with alarm_ready =", "The alarm is not ready any more",
                    "alarm_ready = False", "alarm_ready = \"always\"", "Always ready is the opposite of what you want");
                goals[1] = Make(rng, "Keep the siren silent", "When somebody presses the button, the SIREN starts.\nClick the line with  siren.start().", "click the line with siren.start in it", "They can press as long as they like",
                    "    pass   # stay silent", "    siren.start(loud=True)", "Now it would scream even louder");
                goals[2] = Make(rng, "Switch the alarm towers off", "Every TOWER still has power.\nClick the line with  tower.power(...).", "click the line with tower.power( in it", "The towers go dead",
                    "        tower.power(\"off\")", "        tower.power(\"full\")", "More power? They need less");
                return;
            }

            if (job == HackJob.Tracker)
            {
                file = "guard_tracker.py"; server = "LABORATORY"; intro = "every guard carries a radio that tells where he is";
                start = new[] { "python3 guard_tracker.py", "radios found: all", "positions go to: your map" };
                L("# guard_tracker.py  -  this program knows where every guard is", "A line that starts with # is only a note. Python skips it");
                L("from base import guards, lab_map", "This only loads the list of guards");
                Gap();
                L("access = \"officers\"", null, 0);
                Gap();
                L("def find(guard):", "Right place! Now click the last line inside it");
                L("    place = guard.radio.position()", "This only asks his radio. Look one line further");
                L("    return hide(place)", null, 1);
                Gap();
                L("while access:", "This only repeats everything for ever");
                L("    for guard in guards:", "This only goes from one guard to the next");
                L("        place = find(guard)", "Close. This only starts the part above");
                L("        lab_map.show(place)", null, 2);
                goals[0] = Make(rng, "Give yourself access", "Only officers have ACCESS.\nClick the line that says  access  and make it yours.", "click the line that begins with access =", "The program lets you in",
                    "access = \"you\"", "access = \"nobody\"", "Nobody means not you either");
                goals[1] = Make(rng, "Make the places readable", "The program HIDES the place before it gives it out.\nClick the line with  hide(...).", "click the line with hide( in it", "You can read where they are",
                    "    return place", "    return None", "None means nothing. You want the place");
                goals[2] = Make(rng, "Send the places to your map", "The places go to a MAP in this laboratory.\nClick the line with  show(...).", "click the line with .show( in it", "Every guard gets a mark on your map",
                    "        your_map.show(place)", "        lab_map.print(place)", "Then they would lie in a printer here");
                return;
            }

            if (job == HackJob.Lights)
            {
                file = "power_grid.py"; server = "POWER STATION"; intro = "lamps and computers hang on separate wires. Cut only the lamps";
                start = new[] { "python3 power_grid.py", "backup power: off", "all lamps: 0 %   computers: on" };
                L("# power_grid.py  -  this program runs every lamp in the base", "A line that starts with # is only a note. Python skips it");
                L("from base import lamps, backup", "This only loads the list of lamps");
                Gap();
                L("computer_power = \"on\"", "Leave this one alone. Without it the computers die, and your own connection with them");
                L("lamp_power     = \"on\"", null, 0);
                Gap();
                L("def when_dark():", "Right place! Now click the line inside it, just below");
                L("    backup.start()", null, 1);
                Gap();
                L("while True:", "This only repeats everything for ever");
                L("    for lamp in lamps:", "This only goes from one lamp to the next");
                L("        lamp.light(100)", null, 2);
                L("    if lamp_power == \"off\":", "This is only the question. What happens then is further up");
                L("        when_dark()", "Close. This starts the part above. Change the line inside that part");
                goals[0] = Make(rng, "Cut the lamp wire", "The LAMPS have their own power.\nClick the line that says  lamp_power  and switch it off.", "click the line that begins with lamp_power =", "The lamps have lost their power",
                    "lamp_power     = \"off\"", "lamp_power     = \"full\"", "That makes it brighter");
                goals[1] = Make(rng, "Stop the backup", "When it gets dark, a BACKUP starts.\nClick the line with  backup.start().", "click the line with backup.start in it", "No backup will start",
                    "    pass   # no backup", "    backup.start(fast=True)", "Now it would start even faster");
                goals[2] = Make(rng, "Turn every lamp down", "Every lamp shines at 100 percent.\nClick the line with  light(100).", "click the line with .light( in it", "Every lamp goes down to zero",
                    "        lamp.light(0)", "        lamp.light(50)", "Half the light is still light. They would see you");
                return;
            }

            if (job == HackJob.Sentry)
            {
                file = "sentry_core.py"; server = "FIRE CONTROL"; intro = "three lines decide who the guns obey";
                start = new[] { "python3 sentry_core.py", "sentry guns online", "friends: you.   target: guards" };
                L("# sentry_core.py  -  this program aims the sentry guns", "A line that starts with # is only a note. Python skips it");
                L("from base import sentry_guns, camera", "This only loads the guns");
                Gap();
                var top = new List<System.Action>
                {
                    () => L("friends = [\"guards\"]", null, 0),
                    () => L("target  = \"intruder\"", null, 1),
                    () => L("trigger = \"automatic\"", null, 2)
                };
                Shuffle(top);
                foreach (var b in top) b();
                Gap();
                L("def look(gun):", "This part only looks around. The answer is in the settings at the top");
                L("    who = camera.who_is_there(gun)", "This only asks who is standing there");
                L("    if who in friends:", "Close. This reads the list of friends. Change the list itself, at the top");
                L("        return          # never shoot a friend", "Close. Put yourself on the list at the top");
                L("    if who == target:", "Close. This compares with the target. Change the target itself, at the top");
                L("        gun.shoot(who)", "This only pulls the trigger");
                Gap();
                L("while True:", "This only repeats everything for ever");
                L("    for gun in sentry_guns:", "This only goes from one gun to the next");
                L("        look(gun)", "This only starts the part above");

                goals[0] = Make(rng, "Make friends with the guns", "The guns never shoot their FRIENDS.\nClick the line that says  friends  and put yourself on it.", "click the line that begins with friends =", "The guns know you as a friend",
                    "friends = [\"you\"]", "friends = []", "No friends at all? Then they shoot at you as well");
                goals[1] = Make(rng, "Point them at the guards", "Their TARGET is the intruder. That is you!\nClick the line that says  target.", "click the line that begins with target =", "The guards are the target now",
                    "target  = \"guards\"", "target  = \"everyone\"", "Everyone includes you");
                goals[2] = Make(rng, "Take the trigger", "Who holds the TRIGGER?\nClick the line that says  trigger.", "click the line that begins with trigger =", "The trigger is on your phone",
                    "trigger = \"your_phone\"", "trigger = None", "Then the guns would never fire again");
                return;
            }

            file = "cctv_core.py"; server = "CCTV SERVER 02"; intro = "three lines decide who the cameras work for";
            start = new[] { "python3 cctv_core.py", "cameras online, owner: you", "guards see a recording of an empty base" };
            string room = rng.Next(2) == 0 ? "guard_room" : "watch_desk";
            L("# cctv_core.py  -  this program runs the cameras", "A line that starts with # is only a note. Python skips it");
            L("from base import cameras, " + room, "This only loads the camera list");
            Gap();
            L("owner = \"" + room + "\"", null, 0);
            Gap();
            var parts = new List<System.Action>
            {
                () =>
                {
                    L("def person_seen(cam):", "Right place! Now click the line inside it, just below");
                    L("    " + room + ".warn(cam.name)", null, 1);
                },
                () =>
                {
                    L("def live_picture(cam):", "Right place! Now click the line inside it, just below");
                    L("    " + room + ".show(cam.picture)", null, 2);
                }
            };
            Shuffle(parts);
            foreach (var b in parts) { b(); Gap(); }
            L("while True:", "This only repeats everything for ever");
            L("    for cam in cameras:", "This only goes from one camera to the next");
            L("        if cam.sees_person():", "This is only the question. Who gets warned is further up");
            L("            person_seen(cam)", "Close. This starts the part above. Change the line inside that part");
            L("        live_picture(cam)", "Close. This starts the part above. Change the line inside that part");

            goals[0] = Make(rng, "Take over the cameras", "Who OWNS the cameras?\nClick the line that says  owner  and make it yours.", "click the line that begins with owner =", "The cameras now answer to you",
                "owner = \"you\"", "owner = \"nobody\"", "Without an owner the cameras switch off, and the guards come looking");
            goals[1] = Make(rng, "Silence the warnings", "When a camera sees you, it WARNS the guards.\nClick the line with  warn(...).", "click the line with .warn( in it", "The cameras will never report you again",
                "    pass   # say nothing", "    " + room + ".warn(\"intruder!\")", "That still warns them");
            goals[2] = Make(rng, "Send the picture to you", "The pictures go to the guards' SCREEN.\nClick the line with  show(...).", "click the line with .show( in it", "Live pictures now go to you",
                "    your_phone.show(cam.picture)", "    " + room + ".show(None)", "Their screens would go black at once. Too obvious");
        }

        static Goal Make(System.Random rng, string name, string find, string hint, string done, string good, string bad, string why)
        {
            int right = rng.Next(2);
            return new Goal
            {
                name = name, find = find, hint = hint, done = done, result = good, right = right,
                options = right == 0 ? new[] { good, bad } : new[] { bad, good },
                wrong = right == 0 ? new[] { null, why } : new[] { why, null }
            };
        }

        public int LineOf(int goal) => lines.FindIndex(l => l.goal == goal);

        static readonly Regex Token = new Regex("(#.*$)|(\"[^\"]*\")|\\b(import|from|def|return|if|else|for|in|while|any|pass)\\b|\\b(True|False|None|\\d+\\.?\\d*)\\b|(\\w+)(?=\\()", RegexOptions.Compiled);

        /// Python colours, for Unity's rich text.
        public static string Paint(string s) => Token.Replace(s, m =>
            m.Groups[1].Success ? "<color=#5f7d6c>" + m.Value + "</color>" :
            m.Groups[2].Success ? "<color=#a5d28a>" + m.Value + "</color>" :
            m.Groups[3].Success ? "<color=#cf8fe6>" + m.Value + "</color>" :
            m.Groups[4].Success ? "<color=#e0a868>" + m.Value + "</color>" : "<color=#7fb7f0>" + m.Value + "</color>");
    }
}
