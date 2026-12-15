using System.Collections.Generic;
using System.Linq;
using ProjectMayham.Items;
using ProjectMayham.Quests;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ProjectMayham.Level
{
    /// <summary>
    /// Fills the room slots of the corridor template with rooms (first those the active quests ask for), fills
    /// the loot containers among their furniture, blocks some corridors with barricades, scatters loot and breaks
    /// a few holes through the walls of the maze. Runs
    /// when the scene starts, before <see cref="World.WrapWorld"/> copies the tilemaps around the seam. The raid
    /// seed changes the corridors and room contents; room slots stay fixed.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public partial class RaidGenerator : MonoBehaviour
    {
        /// <summary>A room that was put into a slot.</summary>
        public class PlacedRoom
        {
            public RoomSlot Slot;
            public RoomKind Kind;
            public RoomTemplate Prefab;
            public GameObject Instance;
            public int LootCount;
            public RaidZone Zone;
            /// <summary>True when the kind was asked for by the demands instead of being picked by chance.</summary>
            public bool Forced;
            /// <summary>Loot containers among the furniture of the room.</summary>
            public int ContainerCount;
        }

        private const string RootName = "Raid";
        // Mixed into the seed for the dice of the containers.
        private const int ContainerSalt = 0x2C0FFEE;
        // And for the places of the lost NPCs.
        private const int NpcSalt = 0x51A7E;
        // The exit and the wall maps throw dice of their own too.
        private const int ExitSalt = 0xE817;
        // And the blueprint a raid may hide.
        private const int BlueprintSalt = 0xB1E5;
        // No lost NPC closer than this to the start or the exit, and none moved closer than this to the player.
        private const float NpcClearance = 12f;

        private static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        [Header("Level")]
        [SerializeField] private RoomLibrary library;
        [SerializeField] private Tilemap floorMap;
        [SerializeField] private Tilemap wallMap;
        [Tooltip("Tiles that stop movement but not sight.")]
        [SerializeField] private Tilemap windowMap;

        [Header("Template grid (set by the template builder)")]
        [Tooltip("World cell of the bottom-left tile of the level.")]
        [SerializeField] private Vector2Int gridOrigin;
        [Tooltip("Maze cells per side. A cell is a wall line and the tiles of floor behind it.")]
        [SerializeField, Min(1)] private int cells = 39;

        [Header("Barricades")]
        [Tooltip("Prefabs that lie along their X axis and are as wide as a corridor.")]
        [SerializeField] private GameObject[] barricadePrefabs;
        [SerializeField, Min(0)] private int barricadeCount = 12;
        [Tooltip("Cells between two barricades.")]
        [SerializeField, Min(1)] private int barricadeSpacing = 4;

        [Header("Holes in walls")]
        [Tooltip("Prefabs that lie along their X axis and fill one tile of a wall.")]
        [SerializeField] private GameObject[] holePrefabs;
        [SerializeField, Min(0)] private int holeCount = 12;
        [Tooltip("Cells between two holes.")]
        [SerializeField, Min(1)] private int holeSpacing = 6;
        [Tooltip("A hole is only made where walking to the other side of the wall takes at least this many cells.")]
        [SerializeField, Min(2)] private int holeMinDetour = 12;

        [Header("Corridor loot")]
        [SerializeField] private LootTable corridorLoot;
        [SerializeField, Min(0)] private int corridorLootCount = 10;
        [Tooltip("How much more often loot lies in a dead end than in a passage.")]
        [SerializeField, Min(1f)] private float deadEndLootWeight = 6f;

        [Header("Start and exit")]
        [Tooltip("No loot within a few tiles of these points and no barricades or holes near them (player spawn, exit).")]
        [SerializeField] private Transform[] keepClear;

        [Header("Exit and wall maps")]
        [Tooltip("The way out of the raid: a prefab with RaidExit, put on corridor floor far from the start. Empty: no exit, Esc leaves the raid.")]
        [SerializeField] private GameObject exitPrefab;
        [Tooltip("How far the exit lies from the keep-clear points (the start) at least, in tiles, the short way round. When no floor is that far, the farthest floor.")]
        [SerializeField, Min(0f)] private float exitDistance = 50f;
        [Tooltip("A plan of the floor on corridor walls that tells which way the exit is: a prefab with WallMap.")]
        [SerializeField] private GameObject wallMapPrefab;
        [SerializeField, Min(0)] private int wallMapCount = 12;
        [Tooltip("Tiles between two wall maps at least.")]
        [SerializeField, Min(1f)] private float wallMapSpacing = 18f;
        [Tooltip("Distance from the points above that stays free of barricades, in world units.")]
        [SerializeField, Min(0f)] private float barricadeClearance = 9f;
        [Tooltip("Distance from the points above that stays free of holes, in world units.")]
        [SerializeField, Min(0f)] private float holeClearance = 12f;

        [Header("Blueprints")]
        [Tooltip("Chance that a raid hides the blueprint of a shelter module (one at most) in a container, while there " +
                 "are blueprints to find that the player does not know.")]
        [SerializeField, Range(0f, 1f)] private float blueprintChance = 0.5f;

        [Header("Seed")]
        [Tooltip("Off: every raid gets a new random seed (printed to the console).")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 1;

        // Cells painted into the maze tilemaps, so a preview made in the editor can be taken back.
        [SerializeField, HideInInspector] private List<Vector3Int> paintedFloor = new List<Vector3Int>();
        [SerializeField, HideInInspector] private List<Vector3Int> paintedWalls = new List<Vector3Int>();
        [SerializeField, HideInInspector] private List<Vector3Int> paintedWindows = new List<Vector3Int>();
        // Wall tiles taken out for the holes, to be put back.
        [SerializeField, HideInInspector] private List<Vector3Int> holeCells = new List<Vector3Int>();
        [SerializeField, HideInInspector] private List<TileBase> holeTiles = new List<TileBase>();

        private readonly List<PlacedRoom> rooms = new List<PlacedRoom>();
        private readonly List<GameObject> barricades = new List<GameObject>();
        private readonly List<GameObject> holes = new List<GameObject>();
        private readonly List<GameObject> questPickups = new List<GameObject>();
        private readonly List<RoomKind> missingKinds = new List<RoomKind>();
        private readonly List<LootContainer> containers = new List<LootContainer>();
        private readonly List<LootContainer> questContainers = new List<LootContainer>();
        private readonly List<Npcs.LostNpc> lostNpcs = new List<Npcs.LostNpc>();
        // Tiles a lost NPC can sit on: floor with no wall, window or furniture on it or next to it. Made once a raid.
        private List<Vector2> npcSpots;
        private GameObject exit;
        private LootContainer blueprintContainer;
        private readonly List<GameObject> wallMaps = new List<GameObject>();
        // The containers have dice of their own: what lies in them changes nothing about the rooms, the loot on
        // the floor, the barricades and the holes of a seed.
        private System.Random containerRng;

        public int Seed { get; private set; }
        public IReadOnlyList<PlacedRoom> Rooms => rooms;
        public IReadOnlyList<GameObject> Barricades => barricades;
        public IReadOnlyList<GameObject> Holes => holes;
        /// <summary>Pickups that lie in the raid because the demands asked for them.</summary>
        public IReadOnlyList<GameObject> QuestPickups => questPickups;
        /// <summary>Every loot container of the raid, room by room.</summary>
        public IReadOnlyList<LootContainer> Containers => containers;
        /// <summary>Containers that hold a thing the demands asked to be hidden.</summary>
        public IReadOnlyList<LootContainer> QuestContainers => questContainers;
        /// <summary>The lost NPCs sitting somewhere in this raid.</summary>
        public IReadOnlyList<Npcs.LostNpc> LostNpcs => lostNpcs;
        /// <summary>The exit of the raid, or null without an exit prefab or free floor.</summary>
        public GameObject Exit => exit;
        public IReadOnlyList<GameObject> WallMaps => wallMaps;
        /// <summary>The container that hides this raid's blueprint, or null when the raid has none.</summary>
        public LootContainer BlueprintContainer => blueprintContainer;
        /// <summary>The chance of a blueprint in a raid; the self-tests set it.</summary>
        public float BlueprintChance { get => blueprintChance; set => blueprintChance = Mathf.Clamp01(value); }
        /// <summary>Kinds of rooms that were asked for and found no slot in this raid.</summary>
        public IReadOnlyList<RoomKind> MissingKinds => missingKinds;

        private int Tiles => cells * RoomSizes.CellTiles;

        private void Awake()
        {
            if (!Application.isPlaying) return;

            // A raid is a new day for the dailies. What the quests the player has taken need from this raid; the
            // tracker reports back what was reached.
            QuestLog.CountRaid();
            var demands = QuestLog.BuildRaidDemands();
            Generate(useFixedSeed ? fixedSeed : Random.Range(1, int.MaxValue), demands);
            gameObject.AddComponent<RaidQuestTracker>().Begin(this, demands);
        }

        private void Start()
        {
            var player = FindFirstObjectByType<Player.PlayerStats>();
            if (player != null) gameObject.AddComponent<RaidAtmosphere>().Begin(this, player.transform);
        }

        /// <summary>
        /// Builds a raid. Anything left from an earlier one (also from an editor preview) is removed first.
        /// <paramref name="demands"/> say what has to be in the raid whatever the dice say (rooms and items that
        /// quests need); without them the raid is decided by the seed alone.
        /// </summary>
        public void Generate(int seed, RaidDemands demands = null)
        {
            Clear();
            Seed = seed;
            var rng = new System.Random(seed);
            containerRng = new System.Random(seed ^ ContainerSalt);

            var root = new GameObject(RootName);
            root.transform.SetParent(transform, false);

            var slots = GetComponentsInChildren<RoomSlot>().OrderBy(s => s.name, System.StringComparer.Ordinal).ToList();
            PrepareZones(slots);
            RebuildCorridors(slots, new System.Random(seed ^ 0x2A910));
            var forced = AssignRequiredKinds(slots, demands, rng);
            foreach (var slot in slots)
            {
                var placed = forced.TryGetValue(slot, out var kind)
                    ? PlaceRoom(slot, root.transform, rng, kind, demands)
                    : PlaceRoom(slot, root.transform, rng);
                if (placed != null) rooms.Add(placed);
            }
            // After the rooms: their doors decide which corridor cells are passages.
            PlaceBarricades(root.transform, slots, rng);
            ScatterCorridorLoot(root.transform, slots, rng);
            // Last: a hole opens a wall, and what is a passage or a dead end was decided with the walls whole.
            PlaceHoles(root.transform, slots, rng);
            // With dice of their own: whoever is lost changes nothing else about the raid.
            PlaceLostNpcs(root.transform, new System.Random(seed ^ NpcSalt));
            // So do the exit and the maps that tell the way to it.
            var exitDice = new System.Random(seed ^ ExitSalt);
            PlaceExit(root.transform, slots, exitDice);
            PlaceWallMaps(root.transform, slots, exitDice);
            // A blueprint changes nothing else either: it goes into a container that is filled already.
            PlaceBlueprint(new System.Random(seed ^ BlueprintSalt));
            PlaceStartingPaperclip(root.transform);

            string summary = string.Join(", ", rooms.Select(r => $"{r.Slot.name}={RoomSizes.Title(r.Kind)} ({r.Zone})"));
            Debug.Log($"Raid seed {seed}: {summary}; barricades: {barricades.Count}; holes: {holes.Count}; "
                + $"containers: {containers.Count}, {containers.Count(c => c.HiddenCount > 0)} with loot");
        }

        /// <summary>Removes the rooms, barricades, holes, props and loot of the current raid and restores the empty template.</summary>
        public void Clear()
        {
            for (int i = 0; i < holeCells.Count; i++) wallMap.SetTile(holeCells[i], holeTiles[i]);
            holeCells.Clear();
            holeTiles.Clear();
            foreach (var cell in paintedFloor) floorMap.SetTile(cell, null);
            foreach (var cell in paintedWalls) wallMap.SetTile(cell, null);
            if (windowMap != null)
            {
                foreach (var cell in paintedWindows) windowMap.SetTile(cell, null);
            }
            paintedFloor.Clear();
            paintedWalls.Clear();
            paintedWindows.Clear();
            RestoreCorridors();
            roomZones.Clear();
            rooms.Clear();
            barricades.Clear();
            holes.Clear();
            questPickups.Clear();
            missingKinds.Clear();
            containers.Clear();
            questContainers.Clear();
            lostNpcs.Clear();
            exit = null;
            blueprintContainer = null;
            wallMaps.Clear();
            npcSpots = null;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child.name != RootName) continue;
                Remove(child.gameObject);
            }
        }

        // ---- rooms ----

        /// <summary>
        /// Gives every kind of room the demands ask for a slot of its own, before the rest is filled by chance.
        /// The kind that fits the fewest slots goes first. Draws no random numbers when nothing is asked for,
        /// so a raid without demands is the same as it always was for the same seed.
        /// </summary>
        private Dictionary<RoomSlot, RoomKind> AssignRequiredKinds(List<RoomSlot> slots, RaidDemands demands, System.Random rng)
        {
            var assigned = new Dictionary<RoomSlot, RoomKind>();
            if (demands == null || demands.IsEmpty) return assigned;

            var candidates = demands.Rooms().ToDictionary(kind => kind, kind => slots
                .Where(slot => roomZones[slot] >= demands.MinimumZone(kind) && library.CanPlace(kind, slot.Size))
                .OrderBy(slot => roomZones[slot]).ThenBy(_ => rng.Next()).ToArray());

            bool Assign(RoomKind kind, HashSet<RoomSlot> checkedSlots)
            {
                foreach (var slot in candidates[kind])
                {
                    if (!checkedSlots.Add(slot)) continue;
                    if (assigned.TryGetValue(slot, out var occupant) && !Assign(occupant, checkedSlots)) continue;
                    assigned[slot] = kind;
                    return true;
                }
                return false;
            }

            foreach (var kind in demands.Rooms().OrderBy(kind => candidates[kind].Length))
            {
                if (Assign(kind, new HashSet<RoomSlot>())) continue;
                missingKinds.Add(kind);
                Debug.LogWarning($"RaidGenerator: no free slot for {kind} in {demands.MinimumZone(kind)} or deeper.", this);
            }
            return assigned;
        }

        /// <summary>A gap in the outer walls of a room.</summary>
        public struct RoomDoor
        {
            /// <summary>Middle of the gap, in the line of the wall.</summary>
            public Vector2 Position;
            /// <summary>Unit direction from the gap into the room.</summary>
            public Vector2 Inward;
        }

        /// <summary>
        /// The doors of a placed room, read from the walls painted for this raid: runs of ring tiles with neither wall
        /// nor window on them.
        /// </summary>
        public List<RoomDoor> DoorsOf(PlacedRoom room)
        {
            var doors = new List<RoomDoor>();
            if (room == null || room.Slot == null) return doors;

            var origin = room.Slot.InteriorOrigin;
            var size = room.Slot.Interior;
            // Each side: the first ring tile, the step along it, its length and the way in.
            AddDoors(doors, new Vector2Int(origin.x, origin.y - 1), Vector2Int.right, size.x, Vector2.up);
            AddDoors(doors, new Vector2Int(origin.x, origin.y + size.y), Vector2Int.right, size.x, Vector2.down);
            AddDoors(doors, new Vector2Int(origin.x - 1, origin.y), Vector2Int.up, size.y, Vector2.right);
            AddDoors(doors, new Vector2Int(origin.x + size.x, origin.y), Vector2Int.up, size.y, Vector2.left);
            return doors;
        }

        private void AddDoors(List<RoomDoor> doors, Vector2Int start, Vector2Int along, int length, Vector2 inward)
        {
            int runStart = -1;
            for (int i = 0; i <= length; i++)
            {
                bool open = false;
                if (i < length)
                {
                    var tile = new Vector3Int(start.x + along.x * i, start.y + along.y * i, 0);
                    open = !wallMap.HasTile(tile) && (windowMap == null || !windowMap.HasTile(tile));
                }
                if (open && runStart < 0) runStart = i;
                if (open || runStart < 0) continue;

                // The run of open tiles [runStart, i) is one door.
                // The centre of tile k is start + along * k + 0.5; the middle of the run is the mean of its first and last.
                float middle = (runStart + i - 1) * 0.5f;
                var position = new Vector2(start.x + 0.5f + along.x * middle, start.y + 0.5f + along.y * middle);
                doors.Add(new RoomDoor { Position = position, Inward = inward });
                runStart = -1;
            }
        }

        /// <summary>True when the point lies inside one of the rooms of the raid (or on its outer walls).</summary>
        public bool IsInsideRoom(Vector2 point)
        {
            var cell = new Vector3Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y), 0);
            foreach (var room in rooms)
            {
                if (room.Slot != null && room.Slot.Covers(cell)) return true;
            }
            return false;
        }

        private PlacedRoom PlaceRoom(RoomSlot slot, Transform root, System.Random rng, RoomKind? forcedKind = null, RaidDemands demands = null)
        {
            var zone = roomZones[slot];
            var info = forcedKind.HasValue ? library.Info(forcedKind.Value) : library.PickKind(slot.Size, rng, zone);
            if (info == null)
            {
                Debug.LogWarning($"RaidGenerator: no room fits {slot.name} ({slot.Size}).", slot);
                return null;
            }
            var prefab = library.PickRoom(info.kind, slot.Size, rng);

            var origin = slot.InteriorOrigin;
            var instance = Instantiate(prefab, new Vector3(origin.x, origin.y, 0f), Quaternion.identity, root);
            instance.name = $"{slot.name} - {RoomSizes.Title(info.kind)}";

            // The room brings its ring of outer walls, so the copy also covers the tiles around the floor.
            CopyTiles(instance.Floor, floorMap, origin, paintedFloor);
            CopyTiles(instance.Walls, wallMap, origin, paintedWalls);
            CopyTiles(instance.Windows, windowMap, origin, paintedWindows);
            Remove(instance.Tiles.gameObject);

            var placed = new PlacedRoom
            {
                Slot = slot, Kind = info.kind, Prefab = prefab, Instance = instance.gameObject, Forced = forcedKind.HasValue, Zone = zone
            };
            // What the demands want to lie in a room of this kind goes into the room that was put up for them.
            var wanted = forcedKind.HasValue && demands != null
                ? demands.Items.Where(i => i.Room == info.kind).ToList()
                : null;
            // The containers come first: what was to be hidden and found no container is laid on the floor with the rest.
            placed.ContainerCount = FillContainers(instance, info, wanted, zone);
            placed.LootCount = SpawnRoomLoot(instance, info, rng, zone, wanted);
            return placed;
        }

        private static void CopyTiles(Tilemap source, Tilemap target, Vector2Int origin, List<Vector3Int> painted)
        {
            if (source == null || target == null) return;
            source.CompressBounds();
            foreach (var cell in source.cellBounds.allPositionsWithin)
            {
                var tile = source.GetTile(cell);
                if (tile == null) continue;
                var destination = new Vector3Int(origin.x + cell.x, origin.y + cell.y, 0);
                target.SetTile(destination, tile);
                painted.Add(destination);
            }
        }

        /// <summary>
        /// Puts this raid's contents into the containers of a room and hides what the demands want hidden; the
        /// demands that were served are taken off <paramref name="wanted"/>. Returns the number of containers.
        /// </summary>
        private int FillContainers(RoomTemplate room, RoomLibrary.KindInfo info, List<RaidDemands.ItemDemand> wanted, RaidZone zone)
        {
            var found = room.GetComponentsInChildren<LootContainer>();
            foreach (var container in found) container.Fill(containerRng, info.loot, zone);
            containers.AddRange(found);
            if (wanted == null) return found.Length;

            foreach (var demand in wanted.Where(d => d.Hidden).ToList())
            {
                var fitting = found.Where(c => !c.IsLocked && c.CanHide(demand.Item, demand.Count)).ToList();
                if (fitting.Count == 0)
                {
                    Debug.LogWarning($"RaidGenerator: no container of {room.name} takes {demand.Item.Id}, it is put on the floor.", room);
                    continue;
                }
                var container = fitting[containerRng.Next(fitting.Count)];
                container.Hide(demand.Item, demand.Count);
                questContainers.Add(container);
                wanted.Remove(demand);
            }
            return found.Length;
        }

        private int SpawnRoomLoot(RoomTemplate room, RoomLibrary.KindInfo info, System.Random rng, RaidZone zone, List<RaidDemands.ItemDemand> wanted)
        {
            int spawned = 0;
            bool anyWanted = wanted != null && wanted.Count > 0;
            if (room.LootSpots == null)
            {
                if (anyWanted) Debug.LogWarning($"RaidGenerator: {room.name} has no loot spots, the items asked for it are not placed.", room);
                return 0;
            }

            // Collected first: the markers are removed while the loop runs.
            var spots = room.LootSpots.Cast<Transform>().ToList();

            // What was asked for goes first and takes a spot of its own; ordinary loot does not land there.
            if (anyWanted)
            {
                foreach (var demand in wanted)
                {
                    if (spots.Count == 0)
                    {
                        Debug.LogWarning($"RaidGenerator: {room.name} has too few loot spots for what was asked of it.", room);
                        break;
                    }
                    int index = rng.Next(spots.Count);
                    var spot = spots[index];
                    spots.RemoveAt(index);
                    var pickup = SpawnItem(demand.Item, demand.Count, spot.position, room.transform);
                    if (pickup != null) questPickups.Add(pickup);
                    Remove(spot.gameObject);
                }
            }

            float chance = Mathf.Clamp01(info.lootChance * (zone == RaidZone.Entry ? 0.8f : zone == RaidZone.Deep ? 1.2f : 1f));
            foreach (var spot in spots)
            {
                if (info.loot != null && rng.NextDouble() < chance && SpawnLoot(info.loot, spot.position, room.transform, rng, zone)) spawned++;
                Remove(spot.gameObject);
            }
            return spawned;
        }

        // A given item as its pickup, as opposed to SpawnLoot, which rolls one from a table.
        private static GameObject SpawnItem(ItemDefinition item, int count, Vector3 position, Transform parent)
        {
            if (item == null || item.WorldPrefab == null)
            {
                Debug.LogWarning($"RaidGenerator: the item {(item != null ? item.Id : "(none)")} has no world prefab and cannot be placed.");
                return null;
            }

            var instance = Instantiate(item.WorldPrefab, position, Quaternion.identity, parent);
            if (instance.TryGetComponent<ItemPickup>(out var pickup)) pickup.Set(item, count);
            return instance;
        }

        // ---- barricades ----

        private void PlaceBarricades(Transform root, List<RoomSlot> slots, System.Random rng)
        {
            if (barricadePrefabs == null || barricadePrefabs.Length == 0 || barricadeCount <= 0) return;

            // A barricade goes where a corridor is a plain passage: open at two opposite sides, walls at the others.
            var spots = new List<(Vector2Int cell, bool runsAlongX)>();
            for (int x = 0; x < cells; x++)
            {
                for (int y = 0; y < cells; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (InsideSlot(slots, cell)) continue;

                    bool right = IsOpen(cell, Vector2Int.right), left = IsOpen(cell, Vector2Int.left);
                    bool up = IsOpen(cell, Vector2Int.up), down = IsOpen(cell, Vector2Int.down);
                    if (left && right && !up && !down) spots.Add((cell, true));
                    else if (up && down && !left && !right) spots.Add((cell, false));
                }
            }

            var chosen = new List<Vector2Int>();
            foreach (var spot in spots.OrderBy(_ => rng.Next()))
            {
                if (chosen.Count >= barricadeCount) break;
                if (chosen.Any(c => CellDistance(c, spot.cell) < barricadeSpacing)) continue;

                Vector3 position = CellCenter(spot.cell);
                if (NearKeepClear(position, barricadeClearance)) continue;

                // The prefab lies along X: that blocks a corridor running along Y. Other corridors need a quarter turn.
                var prefab = barricadePrefabs[rng.Next(barricadePrefabs.Length)];
                if (prefab == null) continue;
                var rotation = spot.runsAlongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
                barricades.Add(Instantiate(prefab, position, rotation, root));
                chosen.Add(spot.cell);
            }
        }

        /// <summary>True when the wall line between a cell and its neighbour has a way through: a gap or a door.</summary>
        private bool IsOpen(Vector2Int cell, Vector2Int direction)
        {
            int tiles = Tiles, step = RoomSizes.CellTiles;
            for (int i = 1; i < step; i++)
            {
                Vector2Int tile;
                if (direction.x != 0)
                {
                    int line = direction.x > 0 ? cell.x + 1 : cell.x;
                    tile = new Vector2Int(line * step % tiles, cell.y * step + i);
                }
                else
                {
                    int line = direction.y > 0 ? cell.y + 1 : cell.y;
                    tile = new Vector2Int(cell.x * step + i, line * step % tiles);
                }

                var world = new Vector3Int(gridOrigin.x + tile.x, gridOrigin.y + tile.y, 0);
                if (!wallMap.HasTile(world) && (windowMap == null || !windowMap.HasTile(world))) return true;
            }
            return false;
        }

        private bool InsideSlot(List<RoomSlot> slots, Vector2Int cell)
        {
            // The first floor tile of the cell tells where it is.
            var world = new Vector3Int(gridOrigin.x + cell.x * RoomSizes.CellTiles + 1, gridOrigin.y + cell.y * RoomSizes.CellTiles + 1, 0);
            return slots.Any(s => s.Covers(world));
        }

        /// <summary>Middle of the floor of a cell.</summary>
        private Vector3 CellCenter(Vector2Int cell)
        {
            float middle = (RoomSizes.CellTiles + 1) * 0.5f;
            return new Vector3(gridOrigin.x + cell.x * RoomSizes.CellTiles + middle, gridOrigin.y + cell.y * RoomSizes.CellTiles + middle, 0f);
        }

        /// <summary>Cells between two cells of the wrapped level (the larger of the two axes).</summary>
        private int CellDistance(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Mathf.Max(Mathf.Min(dx, cells - dx), Mathf.Min(dy, cells - dy));
        }

        private bool NearKeepClear(Vector2 position, float distance)
        {
            if (keepClear == null) return false;
            foreach (var point in keepClear)
            {
                if (point != null && WrappedDistance(point.position, position) < distance) return true;
            }
            return false;
        }

        /// <summary>Distance between two points of the wrapped level, across the seam when that is nearer.</summary>
        private float WrappedDistance(Vector2 a, Vector2 b)
        {
            float size = Tiles;
            Vector2 delta = a - b;
            delta.x -= size * Mathf.Round(delta.x / size);
            delta.y -= size * Mathf.Round(delta.y / size);
            return delta.magnitude;
        }

        // ---- holes ----

        private void PlaceHoles(Transform root, List<RoomSlot> slots, System.Random rng)
        {
            if (holePrefabs == null || holePrefabs.Length == 0 || holeCount <= 0) return;

            // Which sides of the cells can be walked through. A hole that is made counts as well, so that the next one
            // is not spent on the same shortcut.
            var openRight = new bool[cells, cells];
            var openUp = new bool[cells, cells];
            var inMaze = new bool[cells, cells];
            for (int x = 0; x < cells; x++)
            {
                for (int y = 0; y < cells; y++)
                {
                    var cell = new Vector2Int(x, y);
                    openRight[x, y] = IsOpen(cell, Vector2Int.right);
                    openUp[x, y] = IsOpen(cell, Vector2Int.up);
                    inMaze[x, y] = !InsideSlot(slots, cell);
                }
            }

            // A hole goes into a wall between two corridors; the walls of the rooms stay whole.
            var spots = new List<(Vector2Int cell, Vector2Int direction)>();
            for (int x = 0; x < cells; x++)
            {
                for (int y = 0; y < cells; y++)
                {
                    if (!inMaze[x, y]) continue;
                    if (!openRight[x, y] && inMaze[(x + 1) % cells, y]) spots.Add((new Vector2Int(x, y), Vector2Int.right));
                    if (!openUp[x, y] && inMaze[x, (y + 1) % cells]) spots.Add((new Vector2Int(x, y), Vector2Int.up));
                }
            }

            int tiles = Tiles, step = RoomSizes.CellTiles, middle = (step + 1) / 2;
            var chosen = new List<Vector2Int>();
            foreach (var spot in spots.OrderBy(_ => rng.Next()))
            {
                if (chosen.Count >= holeCount) break;
                if (chosen.Any(c => CellDistance(c, spot.cell) < holeSpacing)) continue;

                // The middle tile of the piece of wall between the two cells.
                var tile = spot.direction.x != 0
                    ? new Vector3Int(gridOrigin.x + (spot.cell.x + 1) * step % tiles, gridOrigin.y + spot.cell.y * step + middle, 0)
                    : new Vector3Int(gridOrigin.x + spot.cell.x * step + middle, gridOrigin.y + (spot.cell.y + 1) * step % tiles, 0);
                var wall = wallMap.GetTile(tile);
                if (wall == null) continue;

                var position = new Vector3(tile.x + 0.5f, tile.y + 0.5f, 0f);
                if (NearKeepClear(position, holeClearance)) continue;
                // A barricade in one of the two cells would stand right where the player comes out.
                if (barricades.Any(b => WrappedDistance(b.transform.position, position) < step)) continue;

                var other = new Vector2Int((spot.cell.x + spot.direction.x) % cells, (spot.cell.y + spot.direction.y) % cells);
                if (WalkIsShorter(spot.cell, other, holeMinDetour, openRight, openUp)) continue;

                var prefab = holePrefabs[rng.Next(holePrefabs.Length)];
                if (prefab == null) continue;

                wallMap.SetTile(tile, null);
                holeCells.Add(tile);
                holeTiles.Add(wall);
                if (!floorMap.HasTile(tile))
                {
                    // The floor of the corridor behind the wall goes on under the hole.
                    floorMap.SetTile(tile, floorMap.GetTile(tile + new Vector3Int(spot.direction.x, spot.direction.y, 0)));
                    paintedFloor.Add(tile);
                }

                // The prefab lies along X like a wall between a cell and the one above it. Other walls need a quarter turn.
                var rotation = spot.direction.x != 0 ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
                holes.Add(Instantiate(prefab, position, rotation, root));
                chosen.Add(spot.cell);
                if (spot.direction.x != 0) openRight[spot.cell.x, spot.cell.y] = true;
                else openUp[spot.cell.x, spot.cell.y] = true;
            }
        }

        /// <summary>True when one cell can be reached from the other in fewer than <paramref name="limit"/> cells of walking.</summary>
        private bool WalkIsShorter(Vector2Int from, Vector2Int to, int limit, bool[,] openRight, bool[,] openUp)
        {
            var seen = new HashSet<Vector2Int> { from };
            var queue = new Queue<(Vector2Int cell, int walked)>();
            queue.Enqueue((from, 0));
            while (queue.Count > 0)
            {
                var (cell, walked) = queue.Dequeue();
                if (cell == to) return true;
                if (walked + 1 >= limit) continue;

                foreach (var direction in Directions)
                {
                    var next = new Vector2Int((cell.x + direction.x + cells) % cells, (cell.y + direction.y + cells) % cells);
                    // The side between two cells belongs to the left or the lower one of them.
                    bool open = direction.x > 0 ? openRight[cell.x, cell.y]
                        : direction.x < 0 ? openRight[next.x, next.y]
                        : direction.y > 0 ? openUp[cell.x, cell.y]
                        : openUp[next.x, next.y];
                    if (!open || !seen.Add(next)) continue;
                    queue.Enqueue((next, walked + 1));
                }
            }
            return false;
        }

        // ---- loot ----

        private void ScatterCorridorLoot(Transform root, List<RoomSlot> slots, System.Random rng)
        {
            if (corridorLoot == null || corridorLootCount <= 0) return;

            // A dead end is worth a look: loot lies there far more often than in a passage.
            var candidates = new List<Vector3Int>();
            var weights = new List<float>();
            float total = 0f;
            foreach (var cell in floorMap.cellBounds.allPositionsWithin)
            {
                if (!floorMap.HasTile(cell) || wallMap.HasTile(cell)) continue;
                if (windowMap != null && windowMap.HasTile(cell)) continue;
                if (slots.Any(s => s.Covers(cell))) continue;
                var center = new Vector2(cell.x + 0.5f, cell.y + 0.5f);
                if (NearKeepClear(center, 3f)) continue;
                if (barricades.Any(b => Vector2.Distance(b.transform.position, center) < 1.6f)) continue;

                float weight = IsDeadEnd(cell) ? deadEndLootWeight : 1f;
                candidates.Add(cell);
                weights.Add(weight);
                total += weight;
            }

            for (int i = 0; i < corridorLootCount && candidates.Count > 0; i++)
            {
                double pick = rng.NextDouble() * total;
                int index = 0;
                while (index < candidates.Count - 1 && pick >= weights[index]) pick -= weights[index++];

                var cell = candidates[index];
                total -= weights[index];
                candidates.RemoveAt(index);
                weights.RemoveAt(index);
                var position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                SpawnLoot(corridorLoot, position, root, rng, ZoneAt(position));
            }
        }

        /// <summary>True for a floor tile of a corridor cell that has a way out through one side only.</summary>
        private bool IsDeadEnd(Vector3Int tile)
        {
            int tx = tile.x - gridOrigin.x, ty = tile.y - gridOrigin.y;
            int size = Tiles;
            if (tx < 0 || ty < 0 || tx >= size || ty >= size) return false;
            // Tiles of the wall lines belong to the passage between two cells, not to a cell.
            if (tx % RoomSizes.CellTiles == 0 || ty % RoomSizes.CellTiles == 0) return false;

            var cell = new Vector2Int(tx / RoomSizes.CellTiles, ty / RoomSizes.CellTiles);
            int open = 0;
            foreach (var direction in Directions)
            {
                if (IsOpen(cell, direction)) open++;
            }
            return open == 1;
        }

        private static bool SpawnLoot(LootTable table, Vector3 position, Transform parent, System.Random rng, RaidZone zone)
        {
            var entry = table.RollForZone(rng, zone);
            if (entry == null || entry.item == null || entry.item.WorldPrefab == null) return false;

            var instance = Instantiate(entry.item.WorldPrefab, position, Quaternion.identity, parent);
            if (instance.TryGetComponent<ItemPickup>(out var pickup)) pickup.Set(entry.item, table.RollCount(entry, rng));
            return true;
        }

        // ---- lost NPCs ----

        // ---- the exit and the wall maps ----

        private static Vector3Int CellOf(Vector2 point) => new Vector3Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y), 0);

        // How far a point is from the nearest keep-clear point (the start); far when there are none.
        private float ClearanceOf(Vector2 point)
        {
            float nearest = float.MaxValue;
            if (keepClear == null) return nearest;
            foreach (var mark in keepClear)
            {
                if (mark != null) nearest = Mathf.Min(nearest, WrappedDistance(mark.position, point));
            }
            return nearest;
        }

        // The exit: on corridor floor with room on all sides, away from barricades and the lost NPC, as far from the
        // start as asked (or as far as there is).
        private void PlaceExit(Transform root, List<RoomSlot> slots, System.Random dice)
        {
            if (exitPrefab == null) return;
            var spots = NpcSpots()
                .Where(s => !slots.Any(slot => slot.Covers(CellOf(s))))
                .Where(s => barricades.All(b => b == null || WrappedDistance(b.transform.position, s) > 3f))
                .Where(s => lostNpcs.All(n => n == null || WrappedDistance(n.transform.position, s) > 3f))
                .ToList();
            if (spots.Count == 0)
            {
                Debug.LogWarning("RaidGenerator: no corridor floor for the exit.", this);
                return;
            }

            var far = spots.Where(s => ClearanceOf(s) >= exitDistance).ToList();
            if (far.Count == 0)
            {
                float best = spots.Max(ClearanceOf);
                far = spots.Where(s => ClearanceOf(s) >= best - 1f).ToList();
            }
            var spot = far[dice.Next(far.Count)];
            exit = Instantiate(exitPrefab, new Vector3(spot.x, spot.y, 0f), Quaternion.identity, root);
            exit.name = "Exit";
        }

        // Maps hang on straight corridor walls (not at corners, doors, holes or windows), apart from each other.
        private void PlaceWallMaps(Transform root, List<RoomSlot> slots, System.Random dice)
        {
            if (wallMapPrefab == null || wallMapCount <= 0) return;

            var sides = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            var candidates = new List<(Vector2 spot, Vector2Int wall)>();
            foreach (var cell in floorMap.cellBounds.allPositionsWithin)
            {
                if (!floorMap.HasTile(cell) || wallMap.HasTile(cell)) continue;
                if (windowMap != null && windowMap.HasTile(cell)) continue;
                if (slots.Any(s => s.Covers(cell))) continue;

                // A wall on exactly one side: the map hangs on it, the corridor in front.
                int walls = 0;
                var side = Vector2Int.zero;
                foreach (var direction in sides)
                {
                    if (!wallMap.HasTile(cell + (Vector3Int)direction)) continue;
                    walls++;
                    side = direction;
                }
                if (walls != 1) continue;
                var wallCell = cell + (Vector3Int)side;
                var along = new Vector3Int(side.y, side.x, 0);
                if (!wallMap.HasTile(wallCell + along) || !wallMap.HasTile(wallCell - along)) continue;
                if (windowMap != null && (windowMap.HasTile(wallCell) || windowMap.HasTile(wallCell + along) || windowMap.HasTile(wallCell - along))) continue;

                var center = new Vector2(cell.x + 0.5f, cell.y + 0.5f);
                if (NearKeepClear(center, 3f)) continue;
                if (barricades.Any(b => b != null && WrappedDistance(b.transform.position, center) < 2.5f)) continue;
                if (exit != null && WrappedDistance(exit.transform.position, center) < 4f) continue;
                candidates.Add((center, side));
            }

            for (int i = 0; i < wallMapCount && candidates.Count > 0; i++)
            {
                var candidate = i == 0
                    ? candidates.OrderBy(c => WrappedDistance(c.spot, SpawnPoint)).First()
                    : candidates[dice.Next(candidates.Count)];
                if (i == 1 || i == 2)
                {
                    var zoneCandidates = candidates.Where(c => ZoneAt(c.spot) == (RaidZone)i).ToList();
                    if (zoneCandidates.Count > 0) candidate = zoneCandidates[dice.Next(zoneCandidates.Count)];
                }
                var (spot, wall) = candidate;
                // On the wall's face, the picture upright for someone standing in the corridor.
                var position = spot + (Vector2)wall * 0.42f;
                float angle = Mathf.Atan2(wall.y, wall.x) * Mathf.Rad2Deg - 90f;
                var map = Instantiate(wallMapPrefab, new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, angle), root);
                map.name = "WallMap";
                wallMaps.Add(map);
                candidates.RemoveAll(c => WrappedDistance(c.spot, spot) < wallMapSpacing);
            }
        }

        private void PlaceStartingPaperclip(Transform root)
        {
            if (!containers.Any(c => c.IsLocked)) return;
            var pick = ItemDatabase.Find(LootContainer.LockpickId);
            if (pick == null) return;

            // Prefer a nearby walkable tile. Start markers also work in narrow corridors.
            var startTile = CellOf(SpawnPoint);
            var position = SpawnPoint;
            foreach (var offset in new[] { Vector3Int.right, Vector3Int.up, Vector3Int.left, Vector3Int.down })
            {
                var cell = startTile + offset;
                if (!floorMap.HasTile(cell) || wallMap.HasTile(cell)) continue;
                position = floorMap.GetCellCenterWorld(cell);
                break;
            }
            SpawnItem(pick, 1, position, root);
        }

        // One blueprint a raid at most, now and then: hidden in a container it fits, found when searching.
        private void PlaceBlueprint(System.Random dice)
        {
            var module = Shelter.Blueprints.PickForRaid(dice, blueprintChance);
            if (module == null) return;

            var item = module.BlueprintItem;
            var fitting = containers.Where(c => !c.IsLocked && ZoneAt(c.transform.position) != RaidZone.Entry
                && c.CanHide(item, 1)).ToList();
            if (fitting.Count == 0)
            {
                Debug.LogWarning($"RaidGenerator: no container takes the blueprint {item.Id}.", this);
                return;
            }
            blueprintContainer = fitting[dice.Next(fitting.Count)];
            blueprintContainer.Hide(item, 1);
        }

        // One lost NPC a raid at most: picked at random among those not brought home yet, put on free floor.
        private void PlaceLostNpcs(Transform root, System.Random dice)
        {
            var candidates = Npcs.NpcCatalog.All
                .Where(n => n.LostInMaze && n.RaidPrefab != null && !Npcs.NpcRescue.IsRescued(n.Id))
                .OrderBy(n => n.Id, System.StringComparer.Ordinal).ToList();
            if (candidates.Count == 0) return;
            // With one candidate no dice is thrown for the choice: the raids of one lost NPC stay as they were.
            var npc = candidates.Count == 1 ? candidates[0] : candidates[dice.Next(candidates.Count)];

            var spots = NpcSpots().Where(s => !NearKeepClear(s, NpcClearance)).ToList();
            if (spots.Count == 0)
            {
                Debug.LogWarning($"RaidGenerator: no free floor for {npc.Id}.", this);
                return;
            }
            var spot = spots[dice.Next(spots.Count)];
            var instance = Instantiate(npc.RaidPrefab, new Vector3(spot.x, spot.y, 0f), Quaternion.identity, root);
            instance.name = npc.Id;
            if (instance.TryGetComponent<Npcs.LostNpc>(out var lost)) lostNpcs.Add(lost);
        }

        private List<Vector2> NpcSpots()
        {
            if (npcSpots != null) return npcSpots;

            int tiles = Tiles;
            var blocked = new bool[tiles, tiles];
            int furniture = LayerMask.NameToLayer("Furniture");
            foreach (var box in GetComponentsInChildren<BoxCollider2D>())
            {
                if (box.isTrigger || box.gameObject.layer != furniture) continue;
                Vector2 center = box.transform.TransformPoint(box.offset);
                Vector2 half = Vector2.Scale(box.size, box.transform.lossyScale) * 0.5f;
                float hx = Mathf.Abs(half.x), hy = Mathf.Abs(half.y);
                for (int x = Mathf.FloorToInt(center.x - hx + 0.05f); x <= Mathf.CeilToInt(center.x + hx - 0.05f) - 1; x++)
                {
                    for (int y = Mathf.FloorToInt(center.y - hy + 0.05f); y <= Mathf.CeilToInt(center.y + hy - 0.05f) - 1; y++)
                    {
                        int tx = x - gridOrigin.x, ty = y - gridOrigin.y;
                        if (tx >= 0 && ty >= 0 && tx < tiles && ty < tiles) blocked[tx, ty] = true;
                    }
                }
            }

            bool Free(int tx, int ty)
            {
                if (tx < 0 || ty < 0 || tx >= tiles || ty >= tiles || blocked[tx, ty]) return false;
                var cell = new Vector3Int(gridOrigin.x + tx, gridOrigin.y + ty, 0);
                return floorMap.HasTile(cell) && !wallMap.HasTile(cell) && (windowMap == null || !windowMap.HasTile(cell));
            }

            npcSpots = new List<Vector2>();
            for (int tx = 1; tx < tiles - 1; tx++)
            {
                for (int ty = 1; ty < tiles - 1; ty++)
                {
                    // Free itself and on all four sides: room to sit and to be reached.
                    if (!Free(tx, ty) || !Free(tx + 1, ty) || !Free(tx - 1, ty) || !Free(tx, ty + 1) || !Free(tx, ty - 1)) continue;
                    npcSpots.Add(new Vector2(gridOrigin.x + tx + 0.5f, gridOrigin.y + ty + 0.5f));
                }
            }
            return npcSpots;
        }

        // Destroy is not allowed in edit mode (preview), DestroyImmediate is not wanted while playing.
        private static void Remove(GameObject target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        [ContextMenu("Preview raid (random seed)")]
        private void PreviewRandom() => Generate(Random.Range(1, 100000));

        [ContextMenu("Clear preview")]
        private void ClearPreview() => Clear();
    }
}
