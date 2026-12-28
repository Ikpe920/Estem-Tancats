using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public enum BoonType
{
    Damage,          // +dany a cada tret
    FireRate,        // +disparos per segon
    MoveSpeed,       // +velocitat de moviment
    MaxLives,        // +1 cor màxim
    Heal,            // cura cor
    Invulnerability,  // +temps invulnerable
    DashCooldown,    // -recàrrega del dash
    Score,           // punts immediats
    ScoreBoost,      // +% de punts
    SlowEnemies,      // els clients van més lents
    MultiShot,       // projectils extra en ventall
    Pierce,          // els projectils travessen clients
    Explosive,       // els projectils exploten
    SlowOnHit,       // els projectils frenen els clients
    DashDamage,      // el dash fa mal
    HealOnKills,     // cures un cor cada X clients
    MoreChoices,     // una carta més a triar
    None,            // sense segon efecte
    ProjectileSpeed, // projectils més ràpids
    Crit,            // probabilitat de tret crític (×2 de dany)
    FlawlessHeal,    // cures un cor en acabar una onada sense rebre cap cop
    Ricochet,        // els trets reboten a les parets
    Orbit,           // olives que giren al teu voltant i fan mal
    HitWave,         // quan et toquen, una ona empeny i fa mal als clients de prop
    DashRing,        // en fer el dash, llences projectils en cercle
    KillBurst,       // els clients de vegades esclaten en morir

    // ---- complements nous (millores simples) ----
    CritDamage,      // els crítics fan més mal
    Regen,           // cures 1 cor cada tants segons
    Dodge,           // probabilitat d'esquivar un cop
    Area,            // explosions, olives, ones... més grans
    ProjectileSize,  // projectils més grans
    Knockback,       // els trets empenyen
    Rerolls,         // +1 canvi de cartes
    Magnet,          // recull les monedes d'experiència des de més lluny

    // ---- especialitats noves (canvien com es juga) ----
    BackKnives,      // ganivets cap enrere a cada tret
    Soup,            // tolls de sopa que fan mal
    PieRain,         // pastissos que cauen del cel
    Cava,            // esclat de bombolles al teu voltant
    Flame,           // flames davant teu
    Bombs,           // bombes que deixes al terra
    Whip,            // cop de fuet als costats
    Tortilla,        // truites que van i tornen

    Evolution        // plat estrella (evolució d'una especialitat)
}

[System.Serializable]
public class Boon
{
    public string name = "Punta de gelat";        // nom del boón
    public string description = "Els teus trets fan més dany."; // què fa, sense xifres (les posa DishText.Xifres)
    public BoonType type = BoonType.Damage;
    public float amount = 1f;                      // quantitat
    public BoonType type2 = BoonType.None; // segon efecte (per als plats amb risc)
    public float amount2 = 0f;
    public Color color = new Color(0.95f, 0.75f, 0.45f); // color de la carta
    public Sprite icon;                            // opcional
    public int weight = 10;                        // probabilitat que aparegui
    public int maxStacks = 0;                      // 0 = sense limit (és el nivell màxim del plat)
    public float levelAmount = 0f;                 // quantitat dels nivells 2 i següents (0 = la mateixa)
    [System.NonSerialized] public EvoId evo;       // si és un plat estrella, quin
    [System.NonSerialized] public Boon evolvesFrom; // i de quin plat ve
}

// (la pantalla per triar-los: BoonManagerPantalla.cs)
public partial class BoonManager : MonoBehaviour
{
    public Boon[] boons;              // la llibreria de boons
    [Tooltip("Si està activat, la llista de plats es regenera des del codi cada cop que comença l'escena (ignora la còpia guardada a l'escena). Desactiva'l si vols editar els plats a mà a l'Inspector.")]
    public bool useCodeDishes = true;
    public int optionsPerOffer = 3;   // quantes opcions s'ofereixen
    [Tooltip("Plats per experiència (com Vampire Survivors): els clients deixen monedes i, en pujar de nivell, tries un plat. Si està desactivat, s'ofereixen entre onades com abans.")]
    public bool xpMode = true;
    [Tooltip("Quantes especialitats diferents (plats que canvien com es juga) pots tenir alhora, com les armes de Vampire Survivors.")]
    public int maxSpecialties = 6;
    [Tooltip("Quants complements diferents (millores simples) pots tenir alhora, com els objectes passius de Vampire Survivors.")]
    public int maxSides = 6;
    public int everyNWaves = 1;       // s'ofereix cada tantes onades

    public GameObject panel;          // el panell (si el deixes buit, es crea sol)
    public TextMeshProUGUI takenText; // opcional: llista de boons actius

    public PlayerShooting shooting;
    public PlayerMovement movement;
    public PlayerHealth health;

    private int killsPerHeal = 0;
    private int killCounter = 0;
    private int healsPerWave = 0;      // Botifarra: com a molt tants cors per onada
    private int healedThisWave = 0;
    private int flawlessHeal = 0;

    private readonly Dictionary<Boon, int> taken = new Dictionary<Boon, int>();
    private bool picking;
    private Boon[] currentOffer;              // les cartes que s'estan oferint ara
    private Boon[] previousOffer;             // les de l'oferta anterior (surten menys)

    // parelles de plats que van bé junts: si tens un, l'altre surt més
    static readonly BoonType[][] Synergies =
    {
        new[] { BoonType.Explosive, BoonType.MultiShot },
        new[] { BoonType.Explosive, BoonType.Pierce },
        new[] { BoonType.SlowOnHit, BoonType.Explosive },
        new[] { BoonType.SlowOnHit, BoonType.MultiShot },
        new[] { BoonType.FireRate, BoonType.MultiShot },
        new[] { BoonType.DashDamage, BoonType.DashCooldown },
        new[] { BoonType.HealOnKills, BoonType.Explosive },
        new[] { BoonType.HealOnKills, BoonType.FireRate },
        new[] { BoonType.Crit, BoonType.FireRate },
        new[] { BoonType.Crit, BoonType.MultiShot },
        new[] { BoonType.Crit, BoonType.Explosive },
        new[] { BoonType.ProjectileSpeed, BoonType.Pierce },
        new[] { BoonType.Ricochet, BoonType.Pierce },
        new[] { BoonType.Orbit, BoonType.DashDamage },
        new[] { BoonType.DashRing, BoonType.DashCooldown },
        new[] { BoonType.HitWave, BoonType.Invulnerability },
        new[] { BoonType.KillBurst, BoonType.Explosive },
        new[] { BoonType.BackKnives, BoonType.MultiShot },
        new[] { BoonType.Soup, BoonType.Bombs },
        new[] { BoonType.Cava, BoonType.Crit },
        new[] { BoonType.Flame, BoonType.DashDamage },
        new[] { BoonType.PieRain, BoonType.Tortilla },
        new[] { BoonType.Whip, BoonType.BackKnives },
    };
    private Button healButton;                 // l'opció de curar (en lloc d'un plat)
    private TextMeshProUGUI healLabel;
    private TextMeshProUGUI titleText;
    private RectTransform takenStrip;          // la graella d'icones dels plats que ja tens (dins la làmina)
    private GameObject collectionRoot;         // la làmina "ELS TEUS PLATS" (surt mentre mantens Tab / Select)
    private TextMeshProUGUI collectionCounter; // el comptador petit sota els cors
    private TextMeshProUGUI collectionTitle;
    private readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
    public int healAmount = 1;     // cors que cura l'opció de curar
    public int rerollsPerOffer = 1; // quantes vegades pots canviar les cartes a cada oferta (0 = desactivat)

    private int rerollsLeft;
    private Button rerollButton;
    private TextMeshProUGUI rerollLabel;

    // el del jugador 1 (el de l'escena, a l'objecte del WaveSpawner): els menús, el mode de prova, l'experiència...
    public static BoonManager Instance { get; private set; }

    // ---------- COOPERATIU LOCAL: ELS PLATS DE CADA JUGADOR ----------
    // L'experiència i el nivell són de tots (els porta el del jugador 1), però cada jugador tria i té els seus plats:
    // a cada nivell, primer tria el J1 i després el J2 (amb el seu comandament). Els companys tenen un BoonManager
    // propi (CreateFor) que apunta al seu xef; els efectes dels plats van al seu objecte i els conjunts, els plats
    // estrella i la mida de les àrees es guarden per jugador (SetBonuses, Evo, DishArea).
    static readonly List<BoonManager> all = new List<BoonManager>();
    static bool creatingSecondary;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { all.Clear(); Instance = null; creatingSecondary = false; }

    public static IReadOnlyList<BoonManager> All { get { all.RemoveAll(b => b == null); return all; } }

    // els plats d'un company (no del jugador 1)
    public bool IsSecondary { get; private set; }
    public int OwnerIndex => IsSecondary && health != null ? health.PlayerIndex : 0;

    public static BoonManager For(PlayerHealth p)
    {
        if (p == null) return Instance;
        foreach (BoonManager b in All) if (b.health == p) return b;
        return p.PlayerIndex == 0 ? Instance : null;
    }

    // algú està triant un plat (o en té un de pendent): el WaveSpawner s'espera
    public static bool AnyBusy
    {
        get { foreach (BoonManager b in All) if (b.Busy) return true; return false; }
    }

    // algú d'aquest ordinador té la pantalla de triar plat oberta (o l'avís just abans): en línia, la partida s'atura
    public static bool AnyOffering
    {
        get { foreach (BoonManager b in All) if (b.offering) return true; return false; }
    }

    // els plats d'un company nou: s'hi apunta abans de despertar-lo (l'Awake ja ho troba tot posat)
    public static BoonManager CreateFor(PlayerHealth p)
    {
        if (p == null) return null;
        BoonManager existing = For(p);
        if (existing != null && existing.health == p) return existing;
        GameObject go = new GameObject("Plats " + PlayerControls.LabelFor(p.PlayerIndex));
        go.SetActive(false);
        BoonManager b = go.AddComponent<BoonManager>();
        b.health = p;
        b.movement = p.GetComponent<PlayerMovement>();
        b.shooting = p.GetComponent<PlayerShooting>();
        b.IsSecondary = true;
        if (Instance != null) b.xpMode = Instance.xpMode;
        creatingSecondary = true;
        try { go.SetActive(true); }
        finally { creatingSecondary = false; }
        return b;
    }

    void Awake()
    {
        if (creatingSecondary) IsSecondary = true;
        if (!all.Contains(this)) all.Add(this);
        if (!IsSecondary)
        {
            Instance = this;
            DamageKind.FireMul = 1f; // el safrà es torna a guanyar a cada partida
        }
        if (shooting == null) shooting = PlayerRef.Shooting;
        if (movement == null) movement = PlayerRef.Movement;
        if (health == null) health = PlayerRef.Health;

        if (useCodeDishes || boons == null || boons.Length == 0) BuildDefaultBoons();

        // el que és de tota la partida només es reinicia una vegada (no quan arriba un company)
        if (!IsSecondary)
        {
            Enemy.speedMultiplier = 1f; // els boons de lentitud no acumulen entre partides
            SetBonuses.ResetAll();      // els conjunts tampoc
            Evo.ResetAll();             // ni els plats estrella
            DishArea.ResetAll();
        }
        if (panel != null) panel.SetActive(false);
        // les millores del Rebost
        maxSpecialties += PowerUps.Level("esp");
        maxSides += PowerUps.Level("compl");
        rerollsPerOffer += PowerUps.Level("canvis");
        optionsPerOffer = Mathf.Min(5, optionsPerOffer + PowerUps.Level("cartes"));
        if (takenText == null && !IsSecondary) BuildTakenText(); // el comptador i la barra d'experiència: només el J1
        Enemy.OnKilled += HandleKill;
        ScoreManager.OnWaveEnded += HandleWaveEnded;
        
    }

        void OnDestroy()
    {
        if (Instance == this) Instance = null;
        all.Remove(this);
        if (uiCanvas != null && IsSecondary) Destroy(uiCanvas.gameObject);
        Enemy.OnKilled -= HandleKill;
        ScoreManager.OnWaveEnded -= HandleWaveEnded;
        GamepadInput.OnModeChanged -= RefreshPadTexts; // per si es destrueix amb la pantalla oberta
    }

    // Crema catalana: onada acabada sense rebre cap cop → cures un cor
    void HandleWaveEnded(bool flawless)
    {
        healedThisWave = 0; // la Botifarra torna a poder curar a l'onada següent
        if (!flawless || flawlessHeal <= 0 || health == null) return;
        if (health.CurrentLives >= health.maxLives) return;

        health.Heal(flawlessHeal);
        HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2f, "CREMA CATALANA! +" + flawlessHeal + (flawlessHeal > 1 ? " cors" : " cor"), new Color(0.98f, 0.85f, 0.45f));
    }

    void HandleKill(Enemy e)
    {
        if (killsPerHeal <= 0 || health == null) return;
        if (health.CurrentLives >= health.maxLives) return; // amb la vida plena no compta (no es guarden cures per després)
        if (healedThisWave >= healsPerWave) return;          // ja ha curat el que podia en aquesta onada

        killCounter++;
        if (killCounter >= killsPerHeal)
        {
            killCounter = 0;
            healedThisWave++;
            health.Heal(1);
            if (Evo.Has(EvoId.BotifarraFestaMajor, OwnerIndex)) // plat estrella: una traca al voltant
            {
                Fx.Explosion(health.transform.position, 3f * DishArea.Of(OwnerIndex), 1f);
                DishUtil.HitCircle(health.transform.position, 3f * DishArea.Of(OwnerIndex), 6 + DishUtil.BonusOf(health), 8f, DmgKind.Explosion);
            }
            HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 1.6f, "BOTIFARRA! +1 cor", new Color(0.85f, 0.6f, 0.45f), 1.2f);

            // Sobretaula (conjunt): en curar-te per clients, uns segons de tret més ràpid
            if (SetBonuses.Has(SetId.Aftermeal, OwnerIndex) && shooting != null)
            {
                shooting.GrantHaste(4f);
                HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2f, "SOBRETAULA! Tret ràpid", new Color(1f, 0.7f, 0.3f), 1.4f);
            }
        }
    }

    void Reset()
    {
        BuildDefaultBoons();
    }

    void BuildDefaultBoons()
    {
        boons = DefaultDishes();
    }

    // la carta de plats del codi (també la fa servir el Receptari, des del menú)
    // El text de cada plat explica què passa i quan, sense xifres: les del nivell que toca les posa DishText.Xifres.
    // Com a molt, uns 90 caràcters: si no, a la carta la lletra es fa petita.
    public static Boon[] DefaultDishes()
    {
        return new Boon[]
        {
            // ---- plats que donen un buff ----
            MakeBoon("Salsa brava", "Els teus trets fan més dany. La majoria dels altres plats, també.", BoonType.Damage, 1f, new Color(0.95f, 0.45f, 0.35f), 12, 4),
            MakeBoon("Cafè sol", "Dispares més de pressa.", BoonType.FireRate, 0.2f, new Color(0.65f, 0.45f, 0.3f), 12, 4),
            MakeBoon("Macarrons amb tomàquet", "Camines més de pressa.", BoonType.MoveSpeed, 0.6f, new Color(0.95f, 0.6f, 0.4f), 12, 3),
            MakeBoon("Escudella i carn d'olla", "Tens un cor més de vida màxima, i en recuperes un.", BoonType.MaxLives, 1f, new Color(0.95f, 0.45f, 0.6f), 5, 2),
            MakeBoon("Croquetes cruixents", "Quan et toquen, estàs més estona sense que et puguin tornar a fer mal.", BoonType.Invulnerability, 0.3f, new Color(0.9f, 0.75f, 0.45f), 8, 3),
            MakeBoon("Xurros amb xocolata", "Pots tornar a fer el dash més aviat.", BoonType.DashCooldown, 0.2f, new Color(0.7f, 0.45f, 0.35f), 8, 3),
            MakeBoon("Pa amb tomàquet", "Els teus trets volen més de pressa: costa menys encertar.", BoonType.ProjectileSpeed, 3f, new Color(0.95f, 0.55f, 0.4f), 8, 3),
            MakeBoon("Ratafia", "Alguns trets, a l'atzar, són crítics i fan molt més dany.", BoonType.Crit, 0.15f, new Color(0.55f, 0.3f, 0.2f), 7, 3),
            MakeBoon("Oli d'oliva verge", "Tots els clients caminen més a poc a poc.", BoonType.SlowEnemies, 0.1f, new Color(0.65f, 0.75f, 0.3f), 7, 3),

            // ---- plats que canvien com es juga (surten més a les primeres onades) ----
            MakeBoon("Paella mixta", "Dispares més trets alhora, en ventall. Els dels costats fan menys dany que el del mig.", BoonType.MultiShot, 2f, new Color(0.95f, 0.75f, 0.25f), 5, 4, BoonType.None, 0f, 1f),
            MakeBoon("Bunyols de bacallà", "Els teus trets travessen els clients en lloc d'aturar-se al primer.", BoonType.Pierce, 1f, new Color(0.9f, 0.85f, 0.6f), 6, 4),
            MakeBoon("Calçots amb salvitxada", "Quan un tret toca un client, explota i fa el mateix dany als que té a prop.", BoonType.Explosive, 1.5f, new Color(0.95f, 0.4f, 0.2f), 5, 4, BoonType.None, 0f, 0.5f),
            MakeBoon("Sorbet de llimona", "Els clients que toques amb un tret caminen més a poc a poc una estona.", BoonType.SlowOnHit, 0.4f, new Color(0.7f, 0.95f, 0.9f), 6, 4),
            MakeBoon("Pollastre al curri", "Quan fas el dash, fas dany als clients que travesses.", BoonType.DashDamage, 2f, new Color(0.95f, 0.65f, 0.15f), 5, 4),
            MakeBoon("Botifarra amb mongetes", "Si et falten cors, en recuperes un quan despatxes prou clients.", BoonType.HealOnKills, 20f, new Color(0.75f, 0.5f, 0.4f), 5, 4),
            MakeBoon("Crema catalana", "Si acabes una onada sense que et toquin, recuperes cors.", BoonType.FlawlessHeal, 1f, new Color(0.98f, 0.85f, 0.45f), 5, 2),
            MakeBoon("Menú de degustació", "Cada cop que triïs plat, podràs escollir entre més cartes.", BoonType.MoreChoices, 1f, new Color(0.85f, 0.7f, 0.9f), 3, 2),
            MakeBoon("Mandonguilles", "Els teus trets reboten a les parets en lloc de desaparèixer.", BoonType.Ricochet, 1f, new Color(0.7f, 0.42f, 0.28f), 6, 4),
            MakeBoon("Olives farcides", "Unes olives giren al teu voltant i fan dany als clients que toquen.", BoonType.Orbit, 2f, new Color(0.55f, 0.7f, 0.3f), 5, 4, BoonType.None, 0f, 1f),
            MakeBoon("Romesco", "Quan et treuen un cor, surt una ona que fa dany als clients de prop i els empeny.", BoonType.HitWave, 1f, new Color(0.9f, 0.45f, 0.25f), 5, 4),
            MakeBoon("Panellets", "Quan fas el dash, llances panellets en totes direccions.", BoonType.DashRing, 6f, new Color(0.92f, 0.8f, 0.55f), 5, 4),
            MakeBoon("Coca de recapte", "Quan despatxes un client, pot esclatar i fer dany als que té al voltant.", BoonType.KillBurst, 1f, new Color(0.85f, 0.6f, 0.35f), 5, 4),

            // ---- el safrà: el foc fa més mal (abans donava punts) ----
            MakeBoon("Safrà", "Fan més dany les flames de l'Escalivada, la Sopa de galets i les habilitats de foc.", BoonType.ScoreBoost, 0.3f, new Color(0.98f, 0.7f, 0.2f), 6, 4),

            // ---- plats amb risc i recompensa ----
            MakeBoon("Xili amb carn", "Els teus trets fan més dany, però els clients caminen més de pressa.", BoonType.Damage, 2f, new Color(0.85f, 0.25f, 0.2f), 6, 2, BoonType.SlowEnemies, -0.15f),
            MakeBoon("Fondue de formatge", "Dispares més de pressa, però camines més a poc a poc.", BoonType.FireRate, 0.3f, new Color(0.98f, 0.9f, 0.5f), 6, 2, BoonType.MoveSpeed, -0.8f),
            MakeBoon("Fideuà picant", "Els teus trets fan més dany, però el dash triga més a tornar.", BoonType.Damage, 1f, new Color(0.9f, 0.5f, 0.25f), 6, 2, BoonType.DashCooldown, -0.25f),
            MakeBoon("Calamars a la romana", "Camines més de pressa, però quan et toquen estàs menys estona protegit.", BoonType.MoveSpeed, 0.9f, new Color(0.95f, 0.85f, 0.5f), 5, 2, BoonType.Invulnerability, -0.3f),

            // ---- complements nous ----
            MakeBoon("Pebrots de Padró", "Els trets crítics fan encara més dany. Sense crítics (Ratafia) no fa res.", BoonType.CritDamage, 0.5f, new Color(0.35f, 0.65f, 0.25f), 7, 3),
            MakeBoon("Mel i mató", "Si et falten cors, en vas recuperant amb el temps.", BoonType.Regen, 50f, new Color(0.98f, 0.85f, 0.45f), 5, 3),
            MakeBoon("Carquinyolis", "Quan et toquen, pot ser que ho esquivis i no perdis cap cor.", BoonType.Dodge, 0.08f, new Color(0.9f, 0.75f, 0.5f), 7, 3),
            MakeBoon("Vermut", "Les explosions, ones, flames, tolls i olives dels teus plats són més grans.", BoonType.Area, 0.15f, new Color(0.7f, 0.2f, 0.25f), 7, 4),
            MakeBoon("Allioli", "Els teus trets són més grans: costa menys encertar.", BoonType.ProjectileSize, 0.2f, new Color(0.98f, 0.95f, 0.8f), 7, 3),
            MakeBoon("Tomàquet de penjar", "Cada tret empeny una mica enrere el client que toca. Als caps, no.", BoonType.Knockback, 2.5f, new Color(0.9f, 0.3f, 0.25f), 7, 3),
            MakeBoon("Cireres", "Cada cop que triïs plat, podràs canviar les cartes més vegades.", BoonType.Rerolls, 1f, new Color(0.8f, 0.1f, 0.2f), 5, 2),
            MakeBoon("Coca de llardons", "Les monedes d'experiència venen cap a tu des de més lluny.", BoonType.Magnet, 0.4f, new Color(0.9f, 0.7f, 0.4f), 8, 3),

            // ---- especialitats noves ----
            MakeBoon("Pernil tallat a ganivet", "Cada cop que dispares, també llances ganivets cap enrere.", BoonType.BackKnives, 1f, new Color(0.8f, 0.35f, 0.35f), 6, 4),
            MakeBoon("Sopa de galets", "De tant en tant deixes un toll de sopa bullint. Dura " + SoupTrail.Life + " s i fa dany a qui el trepitja.", BoonType.Soup, 1f, new Color(0.95f, 0.75f, 0.4f), 6, 4),
            MakeBoon("Pastís de nata", "Van caient pastissos sobre clients a l'atzar. Fan dany al client i als del voltant.", BoonType.PieRain, 1f, new Color(0.98f, 0.9f, 0.85f), 6, 4),
            MakeBoon("Cava", "De tant en tant, un esclat de bombolles al teu voltant fa dany als clients i els empeny.", BoonType.Cava, 1f, new Color(0.95f, 0.9f, 0.6f), 6, 4),
            MakeBoon("Escalivada", "Davant teu surten flames sense parar, cap on dispares. Fan dany als clients de prop.", BoonType.Flame, 1f, new Color(0.85f, 0.35f, 0.2f), 6, 4),
            MakeBoon("Bombes de la Barceloneta", "Deixes bombes al terra. Esclaten quan s'hi acosta un client, o soles al cap de " + BombDropper.Fuse + " s.", BoonType.Bombs, 1f, new Color(0.6f, 0.4f, 0.3f), 6, 4),
            MakeBoon("Fuet", "Un fuet pica sol, un cop a la dreta i un a l'esquerra. Fa dany a tots els clients que toca.", BoonType.Whip, 1f, new Color(0.7f, 0.3f, 0.25f), 6, 4),
            MakeBoon("Truita de patates", "Llances truites cap al client més proper. Travessen tothom i tornen: poden tocar dos cops.", BoonType.Tortilla, 1f, new Color(0.98f, 0.8f, 0.35f), 6, 4),
        };
    }

    static Boon MakeBoon(string n, string d, BoonType t, float a, Color c, int w,
                         int maxStacks = 0, BoonType t2 = BoonType.None, float a2 = 0f, float levelAmount = 0f)
    {
        Boon b = new Boon();
        b.levelAmount = levelAmount;
        b.name = n;
        b.description = d;
        b.type = t;
        b.amount = a;
        b.color = c;
        b.weight = w;
        b.maxStacks = maxStacks;
        b.type2 = t2;
        b.amount2 = a2;
        return b;
    }

    // clic dret sobre el component → "Regenerar plats": posa la llista nova sense tocar la resta
    [ContextMenu("Regenerar plats")]
    void RegenerateDishes()
    {
        Reset();
    }

    // ---------- OFERIR BOONS ----------

    public bool ShouldOffer(int wave)
    {
        if (xpMode) return false; // els plats ara surten en pujar de nivell (experiència)
        if (boons == null || boons.Length == 0) return false;
        if (everyNWaves <= 0) return false;
        return wave % everyNWaves == 0;
    }

    // tecles per triar carta: 1-5 (fila de dalt i teclat numèric)
    static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    static readonly Key[] NumpadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };

    // comandament: la carta marcada (-1 = cap) i les cartes que hi ha ara
    private int padFocus = -1;
    private float padNextMove;
    private readonly List<DishCardFx> cardFx = new List<DishCardFx>();
    private TextMeshProUGUI subtitleText;

    public IEnumerator OfferBoons()
    {
        Boon[] picked = PickBoons(optionsPerOffer);
        if (picked == null || picked.Length == 0)
        {
            // ja ho tens tot al màxim: les postres (curar-te), si et serveixen de res
            picked = RestCards();
            if (picked == null)
            {
                if (health != null) HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 1.6f, "TOT AL MÀXIM!", new Color(1f, 0.85f, 0.35f), 1.2f);
                yield break;
            }
        }
        RollShiny(picked);

        // si el menú de pausa és obert, la pantalla de plats s'espera (no s'obre per sota de la pausa);
        // en cooperatiu, també la d'un altre jugador (només n'hi ha una d'oberta alhora)
        while (PauseMenu.IsOpen || OtherPanelOpen()) yield return null;

        currentOffer = picked;
        offerUnlockAt = Time.unscaledTime + 0.55f;

        BuildCards(picked);
        BuildTitle();
        if (titleText != null)
        {
            titleText.text = offerTitle ?? (IsSecondary ? PlayerControls.LabelFor(OwnerIndex) + " · Tria un plat" : "Tria un plat");
            titleText.color = IsSecondary ? PlayerControls.LabelColorFor(OwnerIndex) : Paper;
        }
        BuildHealButton();
        RefreshHealButton();
        rerollsLeft = rerollsPerOffer;
        BuildRerollButton();
        RefreshRerollButton();

        panel.SetActive(true);
        bool wasPaused = Time.timeScale == 0f;
        // en línia el temps no el toca aquesta pantalla: l'atura la pausa en línia (NetPause), per a tothom
        bool online = NetGame.Active;
        if (!online) Time.timeScale = 0f; // el joc s'atura per triar

        // amb comandament, la primera carta ja surt marcada; i la pantalla es controla sola (no amb l'EventSystem)
        GamepadInput.CustomScreens++;
        if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        SetPadFocus(PadUI ? 0 : -1);
        GamepadInput.OnModeChanged += RefreshPadTexts;
        RefreshPadTexts();

        while (!picking) // espera que el jugador trii un boó
        {
            // es pot triar amb el ratolí o amb les tecles 1-5 (també el teclat numèric); H per curar-se
            Keyboard kb = IsSecondary ? null : Keyboard.current; // el company tria només amb el seu comandament
            if (kb != null && !picking)
            {
                // currentOffer, no "picked": si es canvien les cartes (reroll), les tecles han de triar les noves
                Boon[] offer = currentOffer != null ? currentOffer : picked;
                for (int i = 0; i < offer.Length && i < DigitKeys.Length; i++)
                {
                    if (kb[DigitKeys[i]].wasPressedThisFrame || kb[NumpadKeys[i]].wasPressedThisFrame)
                    {
                        Choose(offer[i]);
                        break;
                    }
                }

                if (!picking && kb.hKey.wasPressedThisFrame) ChooseHeal();
                if (!picking && kb.rKey.wasPressedThisFrame) TryReroll();

                // el botó d'enrere del mòbil: desmarca el que hi hagi marcat
                if (!picking && AmbDit && kb.escapeKey.wasPressedThisFrame) RefreshPadTexts();
            }

            // comandament: creu o joystick per moure's per les cartes, A per agafar, X per curar, Y per canviar
            Gamepad pad = OfferPad();
            if (pad != null && !picking)
            {
                Boon[] offer = currentOffer != null ? currentOffer : picked;
                float x = pad.leftStick.ReadValue().x;
                int dir = 0;
                if (pad.dpad.left.wasPressedThisFrame) dir = -1;
                else if (pad.dpad.right.wasPressedThisFrame) dir = 1;
                else if (Mathf.Abs(x) > 0.6f && Time.unscaledTime >= padNextMove) dir = x > 0 ? 1 : -1;
                if (Mathf.Abs(x) < 0.3f) padNextMove = 0f;
                if (dir != 0)
                {
                    padNextMove = Time.unscaledTime + 0.25f;
                    SetPadFocus(padFocus < 0 ? 0 : Mathf.Clamp(padFocus + dir, 0, offer.Length - 1));
                    AudioManager.Play("ui_click");
                }
                if (pad.buttonSouth.wasPressedThisFrame)
                {
                    if (padFocus < 0) SetPadFocus(0);
                    else Choose(offer[Mathf.Clamp(padFocus, 0, offer.Length - 1)]);
                }
                if (!picking && pad.buttonWest.wasPressedThisFrame) ChooseHeal();
                if (!picking && pad.buttonNorth.wasPressedThisFrame) TryReroll();
            }
            yield return null;
        }

        GamepadInput.CustomScreens = Mathf.Max(0, GamepadInput.CustomScreens - 1);
        GamepadInput.OnModeChanged -= RefreshPadTexts;
        SetPadFocus(-1);
        previousOffer = currentOffer;
        panel.SetActive(false);
        if (!wasPaused && !online) Time.timeScale = 1f;
    }

    // amb quin comandament es tria: el company, el seu; el J1, el de sempre (en cooperatiu, mai el d'un company)
    Gamepad OfferPad()
    {
        if (IsSecondary)
        {
            PlayerControls c = health != null ? health.GetComponent<PlayerControls>() : null;
            return c != null ? c.Pad : null;
        }
        return PlayerRef.IsCoop && !NetGame.Active ? GamepadInput.ActivePad : Gamepad.current;
    }

    // ---------- AMB EL DIT ----------
    // plats que canvien com es juga (no només números)
    static bool IsMechanic(BoonType t)
    {
        switch (t)
        {
            case BoonType.MultiShot: case BoonType.Pierce: case BoonType.Explosive: case BoonType.SlowOnHit:
            case BoonType.DashDamage: case BoonType.Ricochet: case BoonType.Orbit: case BoonType.HitWave:
            case BoonType.DashRing: case BoonType.KillBurst: case BoonType.HealOnKills:
            case BoonType.BackKnives: case BoonType.Soup: case BoonType.PieRain: case BoonType.Cava:
            case BoonType.Flame: case BoonType.Bombs: case BoonType.Whip: case BoonType.Tortilla:
                return true;
        }
        return false;
    }

    private WaveSpawner waveSpawner;
    int CurrentWave()
    {
        if (waveSpawner == null) waveSpawner = FindAnyObjectByType<WaveSpawner>();
        return waveSpawner != null ? waveSpawner.currentWave : 1;
    }

    // ---------- EXPERIÈNCIA I NIVELLS DEL XEF ----------
    // Cada nivell demana una mica més: 5, 7, 9, 11... (uns 40 nivells en una partida de 40 onades)
    // compartits: els d'un company són els del jugador 1
    private int chefLevel;
    private float xp;
    public int ChefLevel { get { return IsSecondary && Instance != null ? Instance.ChefLevel : chefLevel; } private set { chefLevel = value; } }
    public float Xp { get { return IsSecondary && Instance != null ? Instance.Xp : xp; } private set { xp = value; } }
    public float XpToNext => 6f + 2.6f * ChefLevel; // abans 5 + 2·nivell: pujaves massa de pressa
    private int pendingLevels;
    private bool offering;
    private string offerTitle;

    // s'està triant un plat (o n'hi ha un de pendent per pujar de nivell): el WaveSpawner s'espera abans
    // d'obrir una altra pantalla (la presentació d'un cap, el canvi de sala), perquè no es trepitgin
    public bool Busy => offering || (xpMode && pendingLevels > 0 && !PlayerHealth.IsDying);

    // mode de prova: puja 'n' nivells de cop (les cartes surten una darrere l'altra, com si fos jugant)
    public void DebugLevelUp(int n)
    {
        for (int i = 0; i < n; i++) AddXp(Mathf.Max(0.01f, XpToNext - Xp) / (1f + 0.1f * PowerUps.Level("experiencia")) + 0.001f);
    }

    public void AddXp(float v)
    {
        if (IsSecondary && Instance != null) { Instance.AddXp(v); return; } // l'experiència és de tots
        Xp += v * (1f + 0.1f * PowerUps.Level("experiencia"));
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            ChefLevel++;
            pendingLevels++;
            // cooperatiu local: cada company també tria el seu plat d'aquest nivell
            foreach (BoonManager b in All) if (b != this && b.IsSecondary) b.pendingLevels++;
            Stats.Max("best_level", ChefLevel + 1);
            if (health != null)
                HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 1.8f, "NIVELL " + (ChefLevel + 1) + "!", new Color(1f, 0.85f, 0.35f), 1.2f);
            AudioManager.Play("boon", 0.6f, 1.2f);
        }
    }

    // cooperatiu local: per torns, nivell a nivell (primer el J1, després el J2...)
    bool MyTurn()
    {
        if (IsSecondary)
        {
            // el J1 primer; i els companys per ordre
            if (Instance != null && (Instance.offering || Instance.pendingLevels >= pendingLevels)) return false;
            foreach (BoonManager b in All)
                if (b != this && b.IsSecondary && (b.offering || (b.OwnerIndex < OwnerIndex && b.pendingLevels >= pendingLevels))) return false;
            return true;
        }
        // el J1 s'espera si un company encara no ha triat el plat d'un nivell anterior
        foreach (BoonManager b in All)
            if (b != this && b.IsSecondary && (b.offering || b.pendingLevels > pendingLevels)) return false;
        return true;
    }

    // hi ha la pantalla de triar plat d'un altre jugador oberta?
    bool OtherPanelOpen()
    {
        foreach (BoonManager b in All)
            if (b != this && b.panel != null && b.panel.activeSelf) return true;
        return false;
    }

    // es pot obrir la pantalla de triar plat ara mateix? (no amb la pausa, ni mentre mors, ni enmig d'una altra pantalla)
    // en línia, si la partida només està aturada perquè un altre jugador tria plats, també es pot triar alhora
    bool CanOfferNow()
    {
        return (Time.timeScale > 0.95f || NetPause.OnlyChoosing) && !PlayerHealth.IsDying && !PauseMenu.IsOpen && GamepadInput.CustomScreens == 0
               && (panel == null || !panel.activeSelf);
    }

    IEnumerator LevelUpRoutine()
    {
        offering = true;
        // si no hi ha res a oferir (cap plat, cap plat estrella ni postres), sense càmera lenta ni pantalla:
        // els nivells ja s'han comptat a ChefLevel, només es gasten els pendents
        if (!HasAnyOffer())
        {
            pendingLevels = 0;
            if (health != null) HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 1.6f, "TOT AL MÀXIM!", new Color(1f, 0.85f, 0.35f), 1.2f);
            offering = false;
            yield break;
        }
        pendingLevels--;
        offerTitle = IsSecondary ? PlayerControls.LabelFor(OwnerIndex) + " · Tria un plat"
                                 : "NIVELL " + (ChefLevel + 1 - pendingLevels) + "!  Tria un plat";
        yield return LevelUpWarning(ChefLevel + 1 - pendingLevels);
        if (PlayerHealth.IsDying) { offering = false; yield break; }
        yield return OfferBoons();
        offerTitle = null;
        offering = false;
    }

    // l'avís de pujar de nivell: càmera lenta, un rètol gran i un so, abans que surtin les cartes
    // (així no apareixen de cop enmig del combat)
    IEnumerator LevelUpWarning(int level)
    {
        AudioManager.Play("set", 0.8f, 1.2f);
        if (health != null)
        {
            Fx.Shockwave(health.transform.position, 2f, new Color(1f, 0.85f, 0.35f));
            Fx.Sparkles(health.transform.position, new Color(1f, 0.85f, 0.35f), 10, 1.2f);
        }
        GameObject go = new GameObject("AvisNivell", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 250;
        CanvasScaler cs = go.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        if (Plataforma.Tactil) cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        string warn = IsSecondary
            ? PlayerControls.LabelFor(OwnerIndex) + " · NIVELL " + level + "\n<size=60%>ARA TRIA EL TEU PLAT</size>"
            : "PUJA DE NIVELL!\n<size=60%>NIVELL " + level + " · ARA TRIARÀS UN PLAT</size>";
        TextMeshProUGUI t = MenuScreens.Text(go.transform, warn, 90f,
            new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1600f, 220f), IsSecondary ? PlayerControls.LabelColorFor(OwnerIndex) : Gold, true);
        UIStyle.Outline(t, 0.25f);
        const float dur = 1.1f;
        // el temps de l'avís només corre sense la pausa (amb un 'for', el 'continue' també el feia córrer)
        float k = 0f;
        while (k < dur)
        {
            if (PlayerHealth.IsDying) { Destroy(go); yield break; } // la càmera lenta de la mort mana
            if (PauseMenu.IsOpen) { yield return null; continue; }
            float p = k / dur;
            // el joc es va alentint fins gairebé aturar-se (en línia no: ja l'atura la pausa en línia, per a tothom)
            if (!NetGame.Active) Time.timeScale = Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(p * 2f));
            float pop = p < 0.15f ? Mathf.Lerp(1.8f, 1f, p / 0.15f) : 1f;
            t.transform.localScale = Vector3.one * pop;
            t.alpha = p < 0.8f ? 1f : 1f - (p - 0.8f) / 0.2f;
            yield return null;
            if (!PauseMenu.IsOpen) k += Plataforma.Dt;
        }
        Destroy(go);
        if (!PauseMenu.IsOpen && !NetGame.Active) Time.timeScale = 1f;
    }

    // hi ha alguna carta per oferir? (el mateix que miren PickBoons i RestCards a OfferBoons)
    bool HasAnyOffer()
    {
        if (boons != null)
            foreach (Boon b in boons)
            {
                if (b == null || !CanPick(b)) continue;
                if (DailyChallenge.Is(DailyChallenge.Rule.NomesRars) && RarityOf(b) < Rarity.Rar) continue;
                return true;
            }
        if (AvailableEvolution() != null) return true;
        return RestCards() != null;
    }

    // en línia, als clients: l'amfitrió obre el cofre del cap; aquí cadascú tria els seus plats
    public void OpenChestOnline(string title)
    {
        if (xpMode) StartCoroutine(OpenChest(title));
    }

    // el cofre dels caps: dos plats de regal (en cooperatiu local, cada jugador el seu, l'un darrere l'altre)
    public IEnumerator OpenChest(string title = null)
    {
        yield return OpenOwnChest(title);
        if (IsSecondary) yield break;
        foreach (BoonManager b in new List<BoonManager>(All))
            if (b != null && b != this && b.IsSecondary && b.xpMode) yield return b.OpenOwnChest(title);
    }

    IEnumerator OpenOwnChest(string title)
    {
        while (offering) yield return null;
        offering = true;
        AudioManager.Play("coin_big");
        for (int i = 0; i < 2; i++)
        {
            offerTitle = (IsSecondary ? PlayerControls.LabelFor(OwnerIndex) + " · " : "") + (title ?? "COFRE DEL CAP!") + "  Plat " + (i + 1) + " de 2";
            yield return OfferBoons();
        }
        offerTitle = null;
        offering = false;
    }

    // ---------- ESPAIS I NIVELLS (com Vampire Survivors / Brotato) ----------
    // Només pots tenir 'maxSlots' plats diferents a la taula. Tornar a triar un plat que ja tens el puja
    // de nivell, fins al seu màxim. Quan la taula és plena, només surten millores dels que ja tens
    // (i els plats de curar o de punts, que no ocupen espai).

    public static bool IsConsumable(Boon b)
    {
        return b != null && (b.type == BoonType.Heal || b.type == BoonType.Score);
    }

    // especialitat (canvia com es juga) o complement (millora simple)
    public static bool IsSpecialty(Boon b)
    {
        return b != null && (b.type == BoonType.Evolution || IsMechanic(b.type));
    }

    public int SpecialtiesUsed { get { int n = 0; foreach (KeyValuePair<Boon, int> kv in taken) if (IsSpecialty(kv.Key)) n++; return n; } }
    public int SidesUsed { get { int n = 0; foreach (KeyValuePair<Boon, int> kv in taken) if (!IsSpecialty(kv.Key) && !IsConsumable(kv.Key)) n++; return n; } }
    public int SlotsUsed => SpecialtiesUsed + SidesUsed;
    public int MaxSlotsFor(Boon b) { return IsSpecialty(b) ? maxSpecialties : maxSides; }
    public int UsedFor(Boon b) { return IsSpecialty(b) ? SpecialtiesUsed : SidesUsed; }
    string TablesText() { return "Especialitats " + SpecialtiesUsed + "/" + maxSpecialties + " · Complements " + SidesUsed + "/" + maxSides; }

    public int LevelOf(Boon b) { return b != null && taken.ContainsKey(b) ? taken[b] : 0; }

    public int MaxLevel(Boon b)
    {
        if (b == null) return 1;
        if (b.maxStacks > 0) return b.maxStacks;
        int cap = MaxStacks(b);
        return cap > 0 ? cap : 5;
    }

    // ---------- TOPALLS DELS PLATS ----------

    // quantes còpies d'un tipus de plat es poden acumular (encara que el plat no porti topall propi)
    int MaxStacks(Boon b)
    {
        if (b.maxStacks > 0) return b.maxStacks;

        switch (b.type)
        {
            case BoonType.Damage: return 4;
            case BoonType.FireRate: return 3;
            case BoonType.MoveSpeed: return 2;
            case BoonType.Invulnerability: return 1;
            case BoonType.DashCooldown: return 3;
            case BoonType.SlowEnemies: return 2;
            case BoonType.ScoreBoost: return 4;
            case BoonType.MultiShot: return 1;
            case BoonType.Pierce: return 2;
            case BoonType.Explosive: return 1;
            case BoonType.SlowOnHit: return 2;
            case BoonType.DashDamage: return 2;
            case BoonType.HealOnKills: return 1;
            case BoonType.MoreChoices: return 1;
            case BoonType.ProjectileSpeed: return 2;
            case BoonType.Crit: return 3;
            case BoonType.FlawlessHeal: return 1;
            case BoonType.Ricochet: return 2;
            case BoonType.Orbit: return 2;
            case BoonType.HitWave: return 1;
            case BoonType.DashRing: return 2;
            case BoonType.KillBurst: return 1;
            default: return 0; // sense topall (curar, punts...)
        }
    }

    // còpies acumulades de tots els plats que fan el mateix efecte
    int TypeStacks(BoonType type)
    {
        int total = 0;
        foreach (KeyValuePair<Boon, int> kv in taken)
        {
            if (kv.Key == null) continue;
            if (kv.Key.type == type) total += kv.Value;
            else if (kv.Key.evolvesFrom != null && kv.Key.evolvesFrom.type == type) total += MaxLevel(kv.Key.evolvesFrom);
        }
        return total;
    }

    // aquest plat encara es pot oferir?
    bool CanPick(Boon b)
    {
        if (b == null) return false;

        int stacks = taken.ContainsKey(b) ? taken[b] : 0;
        if (b.maxStacks > 0 && stacks >= b.maxStacks) return false; // ja el té al màxim


        if (!IsConsumable(b))
        {
            foreach (KeyValuePair<Boon, int> kv in taken) if (kv.Key != null && kv.Key.evolvesFrom == b) return false; // ja l'has convertit en plat estrella
            if (!taken.ContainsKey(b) && UsedFor(b) >= MaxSlotsFor(b)) return false; // aquesta taula és plena: només millores
            if (stacks >= MaxLevel(b)) return false;                          // ja és al nivell màxim
        }

        if (b.type == BoonType.Heal && health != null && health.CurrentLives >= health.maxLives) return false; // vida plena: carta morta
        if (!taken.ContainsKey(b) && ConflictsWithTaken(b)) return false; // plats contraris: no es poden tenir alhora
        // amb els cors al màxim, l'Escudella no surt... tret que sigui la parella que falta per al Fuet de Vic
        if (b.type == BoonType.MaxLives && health != null && health.maxLives >= PlayerHealth.MaxLivesCap && !FuetVicNeedsEscudella()) return false;
        // Menú de degustació: el nivell 2 no serveix de res si ja hi ha 5 cartes (el nivell 1 sí, per la Truita de la iaia)
        if (b.type == BoonType.MoreChoices && stacks > 0 && optionsPerOffer >= 5) return false;
        return true;
    }

    bool FuetVicNeedsEscudella()
    {
        return TypeStacks(BoonType.MaxLives) == 0 && TypeStacks(BoonType.Whip) > 0 && !Evo.Has(EvoId.FuetVic, OwnerIndex);
    }

    // ---------- PLATS CONTRARIS ----------
    // Un plat amb risc (p. ex. el Xili: clients més ràpids) i el plat que fa just el contrari (l'Oli: clients
    // més lents) no es poden tenir alhora: si no, el risc no compta. Ho mateix amb la Fondue i els Macarrons,
    // la Fideuà i els Xurros, i els Calamars i les Croquetes.
    bool ConflictsWithTaken(Boon b)
    {
        foreach (KeyValuePair<Boon, int> kv in taken)
        {
            Boon o = kv.Key;
            if (o == null || o == b) continue;
            if (IsRisk(b) && o.type == b.type2) return true;  // tens el remei i aquest és el risc
            if (IsRisk(o) && b.type == o.type2) return true;  // tens el risc i aquest és el remei
        }
        return false;
    }

    static bool IsRisk(Boon b) { return b != null && b.type2 != BoonType.None && b.amount2 < 0f; }

    // ---------- REROLL (canviar les cartes de l'oferta) ----------

    public bool CanReroll()
    {
        if (boons == null || boons.Length == 0) return false;
        foreach (Boon b in boons)
        {
            if (b == null) continue;
            if (CanPick(b)) return true;
        }
        return false;
    }

    public bool RerollCards()
    {
        // intentem que les cartes noves no siguin les mateixes que ja s'estan oferint
        List<Boon> exclou = currentOffer != null ? new List<Boon>(currentOffer) : null;
        Boon[] picked = PickBoons(optionsPerOffer, exclou);
        if (picked == null || picked.Length == 0) picked = PickBoons(optionsPerOffer);
        if (picked == null || picked.Length == 0) return false;

        currentOffer = picked;
        BuildCards(picked);
        RefreshHealButton();
        RefreshRerollButton();
        return true;
    }

    // el jugador demana canviar les cartes (botó o tecla R)
    void TryReroll()
    {
        if (picking || rerollsLeft <= 0) return;
        if (Time.unscaledTime < offerUnlockAt) return; // les cartes acaben de sortir
        if (!CanReroll()) return;
        AudioManager.Play("ui_click");
        if (RerollCards()) rerollsLeft--;
        RefreshRerollButton();
    }

    // pes real d'un plat al sorteig: el que ja ha sortit fa poc pesa menys, les sinergies pesen més
    float EffectiveWeight(Boon b)
    {
        float w = RarityWeight(RarityOf(b)); // comuns, poc comuns, rars i llegendaris

        if (previousOffer != null && System.Array.IndexOf(previousOffer, b) >= 0) w *= 0.25f;
        if (taken.ContainsKey(b) && !IsConsumable(b)) w *= 1.4f; // pujar de nivell el que ja tens
        if (IsMechanic(b.type) && CurrentWave() <= 8) w *= 1.5f;  // a les primeres onades, plats que canvien com es juga
        // el complement que fa evolucionar una especialitat que ja tens surt una mica més (com a Vampire Survivors)
        if (!IsSpecialty(b) && !taken.ContainsKey(b))
            foreach (Evo.Def d in Evo.All)
                if (d.partner == b.type && !Evo.Has(d.id, OwnerIndex) && TypeStacks(d.baseType) > 0) { w *= 1.5f; break; }

        float syn = 1f;
        foreach (BoonType[] pair in Synergies)
        {
            BoonType other;
            if (pair[0] == b.type) other = pair[1];
            else if (pair[1] == b.type) other = pair[0];
            else continue;
            if (TypeStacks(other) > 0) syn *= 1.7f;
        }
        return w * Mathf.Min(syn, 2.5f);
    }

    Boon[] PickBoons(int howMany, List<Boon> exclou = null)
    {
        List<Boon> pool = new List<Boon>();
        foreach (Boon b in boons)
        {
            if (b == null) continue;
            if (!CanPick(b)) continue; // topall propi o del tipus
            if (DailyChallenge.Is(DailyChallenge.Rule.NomesRars) && RarityOf(b) < Rarity.Rar) continue; // repte del dia
            if (exclou != null && exclou.Contains(b)) continue; // no repetim la mateixa carta
            pool.Add(b);
        }
        if (pool.Count == 0)
        {
            // encara que no quedi cap plat, el plat estrella s'ha d'oferir
            // (amb 'exclou' és un canvi de cartes: RerollCards ja torna a provar sense excloure)
            if (exclou != null) return null;
            Boon s = AvailableEvolution();
            return s != null ? new[] { s } : null;
        }

        List<Boon> result = new List<Boon>();
        while (result.Count < howMany && pool.Count > 0)
        {
            float total = 0f;
            foreach (Boon b in pool) total += EffectiveWeight(b);

            float roll = Random.Range(0f, total);
            int chosen = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= EffectiveWeight(pool[i]);
                if (roll < 0f) { chosen = i; break; }
                chosen = i;
            }

            result.Add(pool[chosen]);
            pool.RemoveAt(chosen);
        }

        // plat estrella: si una especialitat és al màxim i tens el seu complement, la carta daurada surt sempre
        Boon star = AvailableEvolution();
        if (star != null)
        {
            if (result.Count >= howMany && result.Count > 0) result[0] = star;
            else result.Insert(0, star);
        }
        return result.ToArray();
    }

    // després que s'hagi posat el xef triat (es fa en carregar l'escena, després de l'Awake)
    void Start()
    {
        // cooperatiu local triat a la sala: el J2 surt ara, abans que el J1 tingui cap plat (és una còpia del J1)
        if (!IsSecondary) CoopLocal.SpawnLobbyPlayers();
        if (PowerUps.Level("esmorzar") > 0) GiveStartingSide();
    }

    // Esmorzar de forquilla (Rebost): comences amb un complement a l'atzar
    void GiveStartingSide()
    {
        List<Boon> options = new List<Boon>();
        foreach (Boon b in boons) if (b != null && !IsSpecialty(b) && !IsConsumable(b) && b.type2 == BoonType.None && CanPick(b)) options.Add(b);
        if (options.Count == 0) return;
        Boon pick = options[Random.Range(0, options.Count)];
        taken[pick] = 1;
        Codex.DiscoverDish(pick);
        Apply(pick);
        RefreshTakenText();
        if (health != null)
            HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2f, "ESMORZAR: " + pick.name, new Color(1f, 0.85f, 0.5f), 2f);
    }

    // ---------- PLATS ESTRELLA ----------

    private readonly Dictionary<EvoId, Boon> starBoons = new Dictionary<EvoId, Boon>();

    Boon AvailableEvolution()
    {
        foreach (Evo.Def d in Evo.All)
        {
            if (Evo.Has(d.id, OwnerIndex)) continue;
            Boon baseDish = null;
            foreach (KeyValuePair<Boon, int> kv in taken)
                if (kv.Key != null && kv.Key.type == d.baseType && kv.Value >= MaxLevel(kv.Key)) { baseDish = kv.Key; break; }
            if (baseDish == null || TypeStacks(d.partner) <= 0) continue;

            if (!starBoons.TryGetValue(d.id, out Boon star))
            {
                star = new Boon();
                star.name = d.name;
                star.description = d.desc;
                star.type = BoonType.Evolution;
                star.color = new Color(1f, 0.78f, 0.25f);
                star.maxStacks = 1;
                star.weight = 0;
                star.evo = d.id;
                starBoons[d.id] = star;
            }
            star.evolvesFrom = baseDish;
            star.icon = GetIcon(baseDish);
            return star;
        }
        return null;
    }

    void ChooseEvolution(Boon star)
    {
        // el plat estrella ocupa el lloc del plat del qual ve (els seus efectes es queden)
        if (star.evolvesFrom != null) taken.Remove(star.evolvesFrom);
        taken[star] = 1;
        Evo.Activate(star.evo, OwnerIndex);
        Codex.DiscoverEvo(star.evo);
        AudioManager.Play("challenge");

        if (star.evo == EvoId.PollastreSafra && movement != null) Ensure<DashFireTrail>(movement.gameObject);
        if (star.evo == EvoId.BotifarraFestaMajor) healsPerWave += 1;

        // els que canvien números es posen ara; la resta els miren els seus components
        if (star.evo == EvoId.BunyolsEmporda && shooting != null) { shooting.pierce += 50; shooting.damage += 1; }
        if (star.evo == EvoId.MandonguillesGegants && shooting != null) { shooting.bounces += 3; shooting.projectileScale += 0.4f; }

        if (health != null)
            HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2.4f,
                "PLAT ESTRELLA! " + star.name + "\n<size=65%>" + DishText.Linies(star.description, 50) + "</size>", new Color(1f, 0.8f, 0.25f), 2.6f);
    }

    private float offerUnlockAt;

    void Choose(Boon boon)
    {
        if (picking) return;
        if (Time.unscaledTime < offerUnlockAt) return; // acaben de sortir: encara no es poden triar
        picking = true;
        if (restBoons.Contains(boon))
        {
            // les postres: no ocupen lloc ni compten com a plat
            AudioManager.Play("heal");
            if (boon.type == BoonType.MaxLives) restMaxLivesGiven++;
            ApplyEffect(boon.type, boon.amount);
            RefreshTakenText();
            return;
        }
        if (boon.type == BoonType.Evolution)
        {
            ChooseEvolution(boon);
            CheckSets();
            RefreshTakenText();
            return;
        }
        AudioManager.Play("boon");

        taken[boon] = (taken.ContainsKey(boon) ? taken[boon] : 0) + 1;
        Codex.DiscoverDish(boon);
        Apply(boon);
        if (RarityOf(boon) == Rarity.Llegendari) Achievements.Unlock("legend");
        if (shiny.Contains(boon)) Achievements.Unlock("shiny");
        if (SpecialtiesUsed >= 6) Achievements.Unlock("fulltable");
        if (shiny.Contains(boon) && taken[boon] < MaxLevel(boon))
        {
            // carta brillant: un nivell de regal
            taken[boon]++;
            Apply(boon);
            if (health != null) HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 1.8f, "BRILLANT! +2 NIVELLS", new Color(1f, 0.9f, 0.4f), 1.2f);
            AudioManager.Play("set", 0.7f, 1.3f);
        }
        shiny.Clear();
        CheckSets();
        RefreshTakenText();
        Debug.Log("Plats: " + boon.name + " (" + boon.description + ")");
    }

    // ---------- PLATS DE CONJUNT ----------

    // activa els conjunts que ara es completen (tens un plat de cada tipus de la parella)
    void CheckSets()
    {
        foreach (SetBonus s in SetBonuses.All)
        {
            if (SetBonuses.Has(s.id, OwnerIndex)) continue;
            if (TypeStacks(s.a) > 0 && TypeStacks(s.b) > 0)
            {
                // un conjunt contrari ja actiu (gel contra foc): aquest no s'activa
                SetBonus blocker = SetBonuses.BlockedBy(s.id, OwnerIndex);
                if (blocker != null)
                {
                    if (!blockedWarned.Contains(s.id) && health != null)
                    {
                        blockedWarned.Add(s.id);
                        HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2.2f,
                            s.name.ToUpper() + " NO CONVIU AMB " + blocker.name.ToUpper(), new Color(0.75f, 0.85f, 1f), 2f);
                    }
                    continue;
                }
                ActivateSet(s);
            }
        }
    }

    private readonly HashSet<SetId> blockedWarned = new HashSet<SetId>();

    void ActivateSet(SetBonus s)
    {
        SetBonuses.Activate(s.id, OwnerIndex);
        Codex.DiscoverSet(s.id);
        AudioManager.Play("set");
        Progression.OnSetCompleted();

        // efectes que es posen una sola vegada, en activar-se
        if (s.id == SetId.Dart && shooting != null) shooting.pierce += 1;

        // la resta d'efectes els consulten directament Projectile, PlayerShooting, DashDamage...
        if (health != null)
        {
            HazardFx.Popup((Vector2)health.transform.position + Vector2.up * 2.4f,
                "CONJUNT! " + s.name + "\n<size=65%>" + DishText.Linies(s.effect, 50) + "</size>",
                new Color(1f, 0.82f, 0.3f), 2.4f);
        }
        Debug.Log("Conjunt: " + s.name + " (" + s.effect + ")");
    }

    // els conjunts que completaria aquest plat si el triessis ara (els que un conjunt contrari no deixa activar, no)
    List<SetBonus> SetsCompletedBy(Boon b)
    {
        List<SetBonus> sets = new List<SetBonus>();
        if (b == null) return sets;
        foreach (SetBonus s in SetBonuses.All)
        {
            if (SetBonuses.Has(s.id, OwnerIndex) || SetBonuses.BlockedBy(s.id, OwnerIndex) != null) continue;

            BoonType other;
            if (s.a == b.type) other = s.b;
            else if (s.b == b.type) other = s.a;
            else continue;
            if (TypeStacks(other) <= 0) continue;

            // dos de contraris alhora: s'activa el primer (com a CheckSets)
            SetId[] against = SetBonuses.ConflictsOf(s.id);
            if (!sets.Exists(o => System.Array.IndexOf(against, o.id) >= 0)) sets.Add(s);
        }
        return sets;
    }

    // ---------- MODE DE PROVA ----------

    public Boon[] Library { get { return boons; } }

    public int StacksOf(Boon b)
    {
        return b != null && taken.ContainsKey(b) ? taken[b] : 0;
    }

    // dona un plat sense topall (el mode de prova)
    public void DebugGive(Boon b)
    {
        if (b == null) return;
        taken[b] = StacksOf(b) + 1;
        Apply(b);
        CheckSets();
        RefreshTakenText();
    }

    // obre ara la pantalla de triar plat
    public bool DebugOffer()
    {
        if (panel != null && panel.activeSelf) return false;
        if (Time.timeScale == 0f) return false;
        StartCoroutine(OfferBoons());
        return true;
    }

    // el nivell que acaba d'aconseguir (ja comptat a 'taken')
    void Apply(Boon boon)
    {
        int level = Mathf.Max(1, LevelOf(boon));
        ApplyEffect(boon.type, AmountFor(boon, level), level);
        if (boon.type2 != BoonType.None) ApplyEffect(boon.type2, boon.amount2, level);
    }

    // ---------- RARESA (comuns, poc comuns, rars i llegendaris) ----------
    public enum Rarity { Comu, PocComu, Rar, Llegendari }

    static readonly string[] Rars = { "Pollastre al curri", "Olives farcides", "Romesco", "Panellets", "Coca de recapte",
        "Pernil tallat a ganivet", "Escalivada", "Bombes de la Barceloneta", "Botifarra amb mongetes", "Menú de degustació" };
    static readonly string[] PocComuns = { "Ratafia", "Escudella i carn d'olla", "Xili amb carn", "Fondue de formatge", "Fideuà picant",
        "Calamars a la romana", "Mandonguilles", "Bunyols de bacallà", "Sorbet de llimona", "Cireres", "Mel i mató", "Crema catalana",
        "Sopa de galets", "Fuet", "Truita de patates", "Cava", "Pastís de nata", "Safrà" };

    public static Rarity RarityOf(Boon b)
    {
        if (b == null) return Rarity.Comu;
        if (b.name == "Paella mixta" || b.name == "Calçots amb salvitxada") return Rarity.Llegendari;
        if (System.Array.IndexOf(Rars, b.name) >= 0) return Rarity.Rar;
        if (System.Array.IndexOf(PocComuns, b.name) >= 0) return Rarity.PocComu;
        return Rarity.Comu;
    }

    static float RarityWeight(Rarity r)
    {
        switch (r)
        {
            case Rarity.PocComu: return 8f;
            case Rarity.Rar: return 4.5f;
            case Rarity.Llegendari: return 2f;
        }
        return 12f;
    }

    public static string RarityName(Rarity r)
    {
        switch (r)
        {
            case Rarity.PocComu: return "POC COMÚ";
            case Rarity.Rar: return "RAR";
            case Rarity.Llegendari: return "LLEGENDARI";
        }
        return "COMÚ";
    }

    public static Color RarityColor(Rarity r)
    {
        switch (r)
        {
            case Rarity.PocComu: return new Color(0.35f, 0.75f, 0.35f);
            case Rarity.Rar: return new Color(0.30f, 0.55f, 0.95f);
            case Rarity.Llegendari: return new Color(1f, 0.75f, 0.15f);
        }
        return new Color(0.85f, 0.82f, 0.78f);
    }

    // ---------- CARTES BRILLANTS: de tant en tant, una carta dona 2 nivells de cop ----------
    private readonly HashSet<Boon> shiny = new HashSet<Boon>();

    void RollShiny(Boon[] offer)
    {
        shiny.Clear();
        foreach (Boon b in offer)
        {
            if (b == null || b.type == BoonType.Evolution || restBoons.Contains(b)) continue;
            int have = taken.ContainsKey(b) ? taken[b] : 0;
            if (MaxLevel(b) - have >= 2 && Random.value < 0.08f) shiny.Add(b);
        }
    }

    // ---------- LES POSTRES: quan ja ho tens tot al màxim ----------
    // Només curar-se, i amb mesura: 1 cor si no tens la vida plena, o +1 cor màxim (com a molt 2 cops per partida).
    // Si no et serveix res d'això, no surt cap carta.
    private readonly HashSet<Boon> restBoons = new HashSet<Boon>();
    private Boon restHeal, restMax;
    private int restMaxLivesGiven;
    const int MaxRestHearts = 2;

    Boon[] RestCards()
    {
        if (restHeal == null)
        {
            restHeal = MakeBoon("Plat de cullera", "Postres, perquè ja ho tens tot al màxim.", BoonType.Heal, 1f, new Color(0.55f, 0.85f, 0.55f), 1);
            restMax = MakeBoon("Escudella i carn d'olla", "Postres: tens un cor més de vida màxima, i en recuperes un. Només surt " + MaxRestHearts + " cops per partida.", BoonType.MaxLives, 1f, new Color(0.95f, 0.45f, 0.6f), 1);
            restBoons.Add(restHeal);
            restBoons.Add(restMax);
        }
        List<Boon> list = new List<Boon>();
        if (health != null && health.CurrentLives < health.maxLives) list.Add(restHeal);
        if (health != null && restMaxLivesGiven < MaxRestHearts && health.maxLives < PlayerHealth.MaxLivesCap) list.Add(restMax);
        return list.Count > 0 ? list.ToArray() : null;
    }

    // la quantitat d'un nivell: el primer fa 'amount', i els següents 'levelAmount' (si en té)
    static float AmountFor(Boon b, int level)
    {
        return level > 1 && b.levelAmount != 0f ? b.levelAmount : b.amount;
    }

    // rendiment decreixent: cada vegada que una millora de tret es repeteix, val un 20% menys que l'anterior
    private readonly Dictionary<BoonType, int> timesApplied = new Dictionary<BoonType, int>();

    float Diminish(BoonType type, float amount)
    {
        int n;
        timesApplied.TryGetValue(type, out n);
        timesApplied[type] = n + 1;
        return amount * Mathf.Pow(DishText.Decreixent, n);
    }

    // com creixen alguns plats amb el nivell (ho apliquen a ApplyEffect i ho expliquen les cartes, a DishText)
    public static int NextKillsPerHeal(int current, float amount) { return current == 0 ? Mathf.RoundToInt(amount) : Mathf.Max(8, current - 4); }
    public static int HealsPerWave(int level) { return level >= 3 ? 2 : 1; }
    public static float RegenEvery(float amount, int level) { return Mathf.Max(20f, amount - 10f * (level - 1)); }
    public static int PanelletsPerLevel(int current, float amount) { return current == 0 ? Mathf.RoundToInt(amount) : 3; } // la segona còpia: +3

    void ApplyEffect(BoonType type, float amount, int level = 1)
    {
        if (DishText.Decreix(type)) amount = Diminish(type, amount);
        switch (type)
        {
            case BoonType.Damage:
                if (shooting != null) shooting.damage = Mathf.Max(1, shooting.damage + Mathf.RoundToInt(amount));
                break;

            case BoonType.FireRate:
                // un percentatge del temps entre trets (així serveix igual al xef que llança lent i al que llança ràpid)
                if (shooting != null) shooting.fireRate = Mathf.Clamp(shooting.fireRate * (1f - amount), 0.07f, 1.5f);
                break;

            case BoonType.MoveSpeed:
                if (movement != null) movement.speed = Mathf.Max(2f, movement.speed + amount);
                break;

            case BoonType.MaxLives:
                if (health != null)
                {
                    int add = Mathf.Min(Mathf.RoundToInt(amount), PlayerHealth.MaxLivesCap - health.maxLives);
                    if (add > 0)
                    {
                        health.maxLives += add;
                        health.Heal(add);
                    }
                    else health.Heal(1); // ja al topall: almenys el deixa ple, com diu la carta
                }
                break;

            case BoonType.Heal:
                if (health != null) health.Heal(Mathf.RoundToInt(amount));
                break;

            case BoonType.Invulnerability:
                if (health != null) health.invulnerabilityTime = Mathf.Max(0.4f, health.invulnerabilityTime + amount);
                break;

            case BoonType.DashCooldown:
                if (movement != null) movement.dashCooldown = Mathf.Max(0.15f, movement.dashCooldown - amount);
                break;

            case BoonType.Score:
                if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(Mathf.RoundToInt(amount));
                break;

            case BoonType.ScoreBoost: // el safrà: el foc fa més mal
                DamageKind.FireMul += amount;
                break;

            case BoonType.SlowEnemies:
                Enemy.speedMultiplier *= (1f - amount); // amb amount negatiu, els clients van més ràpid
                break;

            case BoonType.MultiShot:
                // el ventall té un màxim: 7 trets en total
                if (shooting != null) shooting.extraShots = Mathf.Min(PlayerShooting.MaxExtraShots, shooting.extraShots + Mathf.RoundToInt(amount));
                break;

            case BoonType.Pierce:
                if (shooting != null) shooting.pierce += Mathf.RoundToInt(amount);
                break;

            case BoonType.Explosive:
                if (shooting != null) shooting.explosionRadius += amount;
                break;

            case BoonType.SlowOnHit:
                if (shooting != null)
                {
                    // cada còpia frena més (0,6 → 0,36) i dura més (2 s → 3 s)
                    shooting.slowFactor = Mathf.Max(0.3f, shooting.slowFactor * (1f - amount));
                    shooting.slowDuration = shooting.slowDuration <= 0f ? 2f : shooting.slowDuration + 1f;
                }
                break;

            case BoonType.DashDamage:
                if (movement != null)
                {
                    DashDamage dd = movement.GetComponent<DashDamage>();
                    if (dd == null) dd = movement.gameObject.AddComponent<DashDamage>();
                    dd.damage += Mathf.RoundToInt(amount);
                }
                break;

            case BoonType.HealOnKills:
                // 20 clients, després 16 i 12; com a molt 1 cor per onada (2 al nivell màxim)
                killsPerHeal = NextKillsPerHeal(killsPerHeal, amount);
                healsPerWave = HealsPerWave(level);
                break;

            case BoonType.MoreChoices:
                optionsPerOffer = Mathf.Min(5, optionsPerOffer + Mathf.RoundToInt(amount));
                break;

            case BoonType.ProjectileSpeed:
                if (shooting != null) shooting.projectileSpeed += amount;
                break;

            case BoonType.Crit:
                if (shooting != null) shooting.critChance = Mathf.Min(0.75f, shooting.critChance + amount);
                break;

            case BoonType.FlawlessHeal:
                flawlessHeal += Mathf.RoundToInt(amount);
                break;

            case BoonType.Ricochet:
                if (shooting != null) shooting.bounces += Mathf.RoundToInt(amount);
                break;

            case BoonType.Orbit:
                if (movement != null) Ensure<OrbitingOlives>(movement.gameObject).AddOlives(Mathf.RoundToInt(amount));
                break;

            case BoonType.HitWave:
                if (health != null)
                {
                    RomescoWave wave = Ensure<RomescoWave>(health.gameObject);
                    if (level > 1) { wave.damage += RomescoWave.DamageStep; wave.radius += RomescoWave.RadiusStep; } // cada nivell, més gran i més fort
                }
                break;

            case BoonType.DashRing:
                if (movement != null)
                {
                    PanelletsRing ring = Ensure<PanelletsRing>(movement.gameObject);
                    ring.count += PanelletsPerLevel(ring.count, amount);
                }
                break;

            case BoonType.KillBurst:
                if (movement != null) Ensure<KillBurst>(movement.gameObject).chance = KillBurst.Chance(level);
                break;

            case BoonType.CritDamage:
                if (shooting != null) shooting.critMultiplier += amount;
                break;
            case BoonType.Regen:
                if (health != null) Ensure<RegenHeal>(health.gameObject).every = RegenEvery(amount, level);
                break;
            case BoonType.Dodge:
                if (health != null) health.dodgeChance = Mathf.Min(0.4f, health.dodgeChance + amount);
                break;
            case BoonType.Area:
                DishArea.Add(OwnerIndex, amount);
                break;
            case BoonType.ProjectileSize:
                if (shooting != null) shooting.projectileScale += amount;
                break;
            case BoonType.Knockback:
                if (shooting != null) shooting.knockback += amount;
                break;
            case BoonType.Rerolls:
                rerollsPerOffer += Mathf.RoundToInt(amount);
                break;
            case BoonType.Magnet:
                XpCoin.AddMagnet(OwnerIndex, amount);
                break;

            case BoonType.BackKnives:
                if (shooting != null) shooting.backShots += 1;
                break;
            case BoonType.Soup:
                if (movement != null) Ensure<SoupTrail>(movement.gameObject).level = level;
                break;
            case BoonType.PieRain:
                if (movement != null) Ensure<PieRain>(movement.gameObject).level = level;
                break;
            case BoonType.Cava:
                if (movement != null) Ensure<CavaPop>(movement.gameObject).level = level;
                break;
            case BoonType.Flame:
                if (movement != null) Ensure<Flamethrower>(movement.gameObject).level = level;
                break;
            case BoonType.Bombs:
                if (movement != null) Ensure<BombDropper>(movement.gameObject).level = level;
                break;
            case BoonType.Whip:
                if (movement != null) Ensure<FuetWhip>(movement.gameObject).level = level;
                break;
            case BoonType.Tortilla:
                if (movement != null) Ensure<TortillaThrower>(movement.gameObject).level = level;
                break;

            case BoonType.Evolution:
                break; // els plats estrella s'activen a ChooseEvolution
        }
    }

    static T Ensure<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    // mantenint premut Tab / Select es veu la làmina sencera
    private bool lastUsingPad;
    void Update()
    {
        // pujar de nivell: la pantalla de triar plat surt enmig de l'onada (com Vampire Survivors)
        if (xpMode && pendingLevels > 0 && !offering && CanOfferNow() && MyTurn()) StartCoroutine(LevelUpRoutine());
        UpdateXpBar();

        if (collectionRoot == null) return;
        bool held = PlayerControls.DishListHeld();
        if (taken.Count == 0) held = false;
        if (collectionRoot.activeSelf != held) collectionRoot.SetActive(held);
        if (GamepadInput.UsingGamepad != lastUsingPad) { lastUsingPad = GamepadInput.UsingGamepad; RefreshCounter(); }
    }
}
