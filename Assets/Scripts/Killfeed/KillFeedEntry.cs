[System.Serializable]
public class KillFeedEntry {
    public string killerName;
    public string victimName;
    public string weaponName;
    public ulong killerClientId;
    public ulong victimClientId;

    // Presence messages (player joined / left) reuse the killer + weapon slots:
    // killerName is the player's name and weaponName is "joined" / "left".
    public bool isSystemMessage;
    public bool isJoin;
}
