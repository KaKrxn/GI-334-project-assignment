using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

[Serializable]
internal sealed class CampaignSave
{
    public int nation, turn, year, oceanEdge, selected, selectedPortShip, openTown = -1;
    public bool coastDiscovered, firstLandfall, firstColony, firstSale, europeOpen, hexLabels;
    public Vector3 cameraPosition;
    public float zoom;
    public string randomState;
    public Tile[] tiles;
    public Side[] sides;
    public Piece[] units;
    public Market europe;
    public long kingSugarSold, kingTobaccoSold, kingCottonSold;
    public bool kingQuestCompleted, declaredIndependence;

    [Flags]
    public enum TileFog { None = 0, Fog = 1, Dark = 2, Visible = 4 }

    [Serializable] public sealed class Tile
    {
        public int type, terrainArt, forestArt, moveCost, worker, yield;
        public TileFog fog;
        public bool forest, river, special;
        public int[] resources, occupants;
    }

    [Serializable] public sealed class Side
    {
        public int money;
        public bool met, peace;
        public Settlement[] towns;
    }

    [Serializable] public sealed class Settlement
    {
        public int tile, crosses, bells, hammers, lastTurn, student, teacher, training;
        public int[] warehouse, workers, buildingLevels;
        public int constructionBuilding, constructionTurns;
        public long customsTaxCollected;
    }

    [Serializable] public sealed class Piece
    {
        public int side, type, status, tile, destination, move, strength, tools, muskets, horses;
        public bool naval, expedition, active, visible, shown, armed, hasMusket, hasHorse;
        public int[] passengers;
        public Hold[] cargo;
    }

    [Serializable] public sealed class Hold
    {
        public int product, quantity;
    }

    [Serializable] public sealed class Market
    {
        public int lastTurn, lastImmigrationTurn;
        public Quote[] quotes;
        public int[] docked, immigrants;
        public Voyage[] outbound, inbound;
        public Import[] imports;
    }

    [Serializable] public sealed class Quote { public int bid, ask, quantity; }
    [Serializable] public sealed class Voyage { public int ship, turns; }
    [Serializable] public sealed class Import { public int ship; public int[] holds; }
}

internal static class CampaignStorage
{
    private const int Version = 2;
    private static CampaignSave pending;
    internal static string DirectoryOverride { private get; set; }
    private static string SavePath => Path.Combine(
        DirectoryOverride ?? Path.Combine(Application.persistentDataPath, MainMenu.GameTitle), "campaign-v1.json");

    [Serializable] private sealed class Envelope
    {
        public int version;
        public string payload, checksum;
    }

    internal static void Write(CampaignSave save)
    {
        string path = SavePath;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string payload = JsonUtility.ToJson(save);
        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Envelope
        {
            version = Version, payload = payload, checksum = Checksum(payload)
        }));
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(temporary, path, Read(path) != null ? path + ".bak" : null);
            else
                File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    internal static CampaignSave Find(out bool backup)
    {
        CampaignSave save = Read(SavePath);
        backup = save == null;
        return save ?? Read(SavePath + ".bak");
    }

    internal static bool SaveFileExists => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

    internal static void QueueLoad(CampaignSave save) => pending = save;

    internal static CampaignSave TakePending()
    {
        CampaignSave save = pending;
        pending = null;
        return save;
    }

    private static CampaignSave Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            Envelope envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            if (envelope == null || (envelope.version != 1 && envelope.version != Version) ||
                string.IsNullOrEmpty(envelope.payload) ||
                envelope.checksum != Checksum(envelope.payload)) return null;
            CampaignSave save = JsonUtility.FromJson<CampaignSave>(envelope.payload);
            if (save == null || save.nation < 0 || save.nation >= 5 ||
                save.tiles?.Length != GameManager.WIDTH * GameManager.HEIGHT ||
                save.sides?.Length != Enum.GetValues(typeof(Nation)).Length ||
                save.europe?.quotes?.Length != 16 || save.units == null || string.IsNullOrEmpty(save.randomState))
                return null;
            if (envelope.version == 1)
            {
                // First-version saves collapsed an unseen tile without overlays into the same value as explored fog.
                foreach (CampaignSave.Tile tile in save.tiles)
                    tile.fog = (int)tile.fog switch
                    {
                        0 => CampaignSave.TileFog.Visible,
                        2 => CampaignSave.TileFog.Fog | CampaignSave.TileFog.Dark,
                        _ => CampaignSave.TileFog.Fog
                    };
            }
            return save;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
        {
            Debug.LogWarning($"Campaign save could not be read: {error.Message}");
            return null;
        }
    }

    private static string Checksum(string payload)
    {
        using (SHA256 sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }
}
