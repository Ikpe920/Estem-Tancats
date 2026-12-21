using UnityEngine;

// Puntuació de la partida: cada client que despatxes suma punts, i si els encadenes sense
// parar (ratxa) o sense rebre mal el multiplicador puja. Rebre un cop talla la ratxa.
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;
    public static event System.Action<bool> OnWaveEnded; // true = onada acabada sense cops

    public int totalScore;
    public float scoreMultiplier = 1f; // el multiplicador dels plats (Safrà, Torrons...)

    [Header("Ratxa (combo)")]
    public float comboWindow = 4f;        // segons que tens per despatxar el següent client
    public int killsPerTier = 5;          // clients seguits per pujar un graó
    public float tierBonus = 0.25f;       // el que puja el multiplicador a cada graó
    public float maxComboMultiplier = 3f; // topall del multiplicador de ratxa

    [Header("Bonus d'onada")]
    public int waveBonusPerWave = 40;     // punts per número d'onada en acabar-la
    public int flawlessFactor = 2;        // ×2 si l'onada s'acaba sense rebre cap cop

    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public float ComboTimeLeft { get; private set; }

    public float ComboMultiplier
    {
        get { return Mathf.Min(maxComboMultiplier, 1f + (Combo / Mathf.Max(1, killsPerTier)) * tierBonus); }
    }

    private bool hitThisWave;
    // l'última onada acabada ha estat perfecta (en línia s'envia als clients)
    public bool LastWaveFlawless { get; private set; }

    // en línia, als clients: els punts són els de l'amfitrió (NetGameState)
    public void ApplyNet(int score, int combo, int maxCombo, float comboLeft, float mul)
    {
        totalScore = score;
        Combo = combo;
        MaxCombo = Mathf.Max(MaxCombo, maxCombo);
        ComboTimeLeft = comboLeft;
        // el multiplicador no es toca: és el dels plats d'aquest jugador (el fa servir l'AddScore d'aquí)
    }

    // en línia, als clients: l'amfitrió ha acabat l'onada (les monedes, el rètol... ho escolten)
    public static void RaiseWaveEnded(bool flawless) { OnWaveEnded?.Invoke(flawless); }

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (Combo <= 0) return;
        if (NetGame.IsClientOnly) return; // la ratxa la porta l'amfitrió

        ComboTimeLeft -= Time.deltaTime; // amb el joc pausat (triar plat) la ratxa no corre
        if (ComboTimeLeft <= 0f) EndCombo();
    }

    // punts "plans" (recollectables, plats): només compta el multiplicador dels plats
    public void AddScore(int amount)
    {
        int gained = Mathf.RoundToInt(amount * scoreMultiplier);
        if (NetGame.IsClientOnly)
        {
            NetGameState.SendScore(gained); // en línia: la puntuació és de l'equip i la porta l'amfitrió
            return;
        }
        totalScore += gained;
    }

    // amfitrió: punts que ha guanyat un client (ja amb el multiplicador dels seus plats)
    public void AddNetScore(int gained) { totalScore += gained; }

    // un client despatxat: puja la ratxa i els punts depenen del multiplicador actual
    public void AddKill(int basePoints, Vector2 at)
    {
        int before = Mathf.FloorToInt(ComboMultiplier * 100f);

        Combo++;
        if (Combo > MaxCombo) MaxCombo = Combo;
        Progression.OnCombo(Combo);
        ComboTimeLeft = comboWindow;

        totalScore += Mathf.RoundToInt(basePoints * ComboMultiplier * scoreMultiplier);

        // avís quan puges de graó
        if (Combo >= killsPerTier && Mathf.FloorToInt(ComboMultiplier * 100f) > before)
        {
            AudioManager.Play("combo");
            HazardFx.Popup(at, "RATXA ×" + ComboMultiplier.ToString("0.00").Replace('.', ','), new Color(1f, 0.8f, 0.3f));
        }
    }

    // el jugador ha rebut un cop: es talla la ratxa i l'onada ja no és "perfecta"
    public void NotifyPlayerHit()
    {
        hitThisWave = true;
        EndCombo();
    }

    void EndCombo()
    {
        Combo = 0;
        ComboTimeLeft = 0f;
    }

    // l'onada s'ha acabat: bonus per onada (doble si no t'han tocat). Torna el que ha sumat.
    public int EndWave(int wave, Vector2 at)
    {
        int bonus = waveBonusPerWave * Mathf.Max(1, wave);
        bool flawless = !hitThisWave;
        LastWaveFlawless = flawless;
        if (flawless) bonus *= Mathf.Max(1, flawlessFactor);
        hitThisWave = false;
        OnWaveEnded?.Invoke(flawless);
        AudioManager.Play(flawless ? "wave_perfect" : "wave_clear");

        int gained = Mathf.RoundToInt(bonus * scoreMultiplier);
        totalScore += gained;
        HazardFx.Popup(at, (flawless ? "SERVEI PERFECTE +" : "ONADA +") + gained,
            flawless ? new Color(0.55f, 0.95f, 0.6f) : new Color(1f, 0.9f, 0.4f));
        return gained;
    }
}
