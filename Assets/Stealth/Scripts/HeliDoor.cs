namespace ProjectStealth
{
    /// "E  Get in". Only when everything is done and it stands on the ground.
    public class HeliDoor : Interactable
    {
        public ExtractionHeli heli;
        public override bool Available { get { prompt = "Get in the helicopter"; return heli && heli.Ready && MissionManager.Instance.ReadyToExtract; } }
        public override void Use(PlayerController player) { MissionManager.Instance.Board(); }
    }
}
