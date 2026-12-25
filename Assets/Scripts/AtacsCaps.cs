using System.Collections.Generic;

// =====================================================================
//  ELS ATACS DELS CAPS, AL BESTIARI
// =====================================================================
// Què fa cada cap i com se n'escapa. Es veuen al Receptari quan l'has vençut per primer cop.
// Si canvies un atac a BossBrain o BossProves, canvia'l també aquí.
public static class AtacsCaps
{
    public enum Quan { Sempre, MitjaVida, PocaVida }

    public class Atac
    {
        public string cap, nom, desc;
        public Quan quan;
    }

    static Atac A(string cap, Quan quan, string nom, string desc)
    {
        return new Atac { cap = cap, quan = quan, nom = nom, desc = desc };
    }

    // l'atac de quan li queda poca vida és el mateix per a tots, amb el projectil de cadascú
    static Atac Final(string cap, string nom, string trets)
    {
        return A(cap, Quan.PocaVida, nom, "Es para, agafa aire i treu tres corones seguides de " + trets + " que giren. Allunya't i passa pels forats.");
    }

    public static readonly Atac[] Tots =
    {
        A("Critic", Quan.Sempre, "UNA ESTRELLA!", "Et llança uns quants ventalls d'estrelles seguits. Mou-te de costat."),
        A("Critic", Quan.Sempre, "NOTA FINAL!", "Salta al cercle vermell i, en caure, treu estrelles cap a tot arreu. Surt del cercle."),
        A("Critic", Quan.Sempre, "LA CRÍTICA ESCRITA", "Trepitja tots els plats daurats abans que s'acabi el temps i quedarà marejat. Si no, plou la mala nota."),
        A("Critic", Quan.MitjaVida, "ESTRELLES FUGACES!", "Tres corones d'estrelles que fan corba, cada una cap a un costat."),
        Final("Critic", "ÚLTIM PLAT!", "estrelles"),

        A("Borratxo", Quan.Sempre, "SALUT!", "Llança ampolles a prop teu. On cauen esclaten i deixen un toll de cervesa que et frena."),
        A("Borratxo", Quan.Sempre, "DE CAP A LA PARET", "Carrega fins a la paret. Aparta't quan la línia deixi de seguir-te: si no toca ningú, s'estavella i queda marejat."),
        A("Borratxo", Quan.MitjaVida, "HIC!", "Carrega un parell de cops cap a tu i deixa cervesa per on passa."),
        A("Borratxo", Quan.MitjaVida, "BUUURP!", "Un rot en forma de con, que fa mal i t'empeny. Posa't al seu costat o allunya't."),
        Final("Borratxo", "LA DARRERA... HIC!", "cerveses"),

        A("XefRenegat", Quan.Sempre, "FLAMBÉ!", "Un llançaflames que et va seguint a poc a poc. Allunya't o dona-li la volta de pressa."),
        A("XefRenegat", Quan.Sempre, "A LA PAELLA!", "Paelles que cauen a prop teu, esclaten i deixen foc a terra."),
        A("XefRenegat", Quan.Sempre, "COMANDA!", "S'encenen unes rajoles per ordre. Recorda'l i ves-hi en el mateix ordre: la resta es crema."),
        A("XefRenegat", Quan.MitjaVida, "AJUDANTS!", "Crida uns quants clients perquè l'ajudin."),
        A("XefRenegat", Quan.MitjaVida, "ANELL DE FOC", "Marca cercles al seu voltant i un on ets tu. Surt-ne abans que s'encenguin."),
        Final("XefRenegat", "TOT AL FOC!", "paelles"),

        A("ClientVIP", Quan.Sempre, "PROPINA!", "Pluja de bitllets a prop teu. Surt dels cercles verds."),
        A("ClientVIP", Quan.Sempre, "BOMBA DE PROPINA", "Desapareix, surt en un altre lloc i deixa una bomba de propina on era. A mitja vida en deixa tres."),
        A("ClientVIP", Quan.Sempre, "VENTALLS DE BITLLETS", "Ventalls de bitllets que fan corba, uns cap a cada costat."),
        A("ClientVIP", Quan.Sempre, "QUIN ÉS EL DE DEBÒ?", "Surt amb uns dobles iguals. Dispara només al que li cauen monedes."),
        A("ClientVIP", Quan.MitjaVida, "TOT PAGAT!", "Una espiral de bitllets en dues direccions. Gira al seu voltant."),
        Final("ClientVIP", "PAGO JO!", "bitllets"),

        A("Inspectora", Quan.Sempre, "INFORME!", "Es queda quieta i treu una espiral de papers. Gira al seu voltant."),
        A("Inspectora", Quan.Sempre, "SEGELL!", "Marca un quadre vermell on ets i hi pica el segell, uns quants cops seguits. No paris de moure't."),
        A("Inspectora", Quan.Sempre, "UN, DOS, TRES, PICA PARET!", "Quan cridi QUIETS!, no et moguis gens fins que digui que continuïs."),
        A("Inspectora", Quan.MitjaVida, "ZONA TANCADA!", "Tanca un terç de la sala una estona. Surt-ne quan faci pampallugues: a dins et fas mal."),
        Final("Inspectora", "CLAUSURAT!", "papers"),

        A("Sommelier", Quan.Sempre, "MARIDATGE!", "Ampolles que cauen a prop teu i deixen tolls de vi que et frenen."),
        A("Sommelier", Quan.Sempre, "TAST!", "Una corona de taps de suro cap a tot arreu. Passa pels forats."),
        A("Sommelier", Quan.Sempre, "NEGRE O BLANC?", "El terra es tenyeix a franges. Corre a la del vi que demana; si diu TOT MENYS, a l'altra."),
        A("Sommelier", Quan.MitjaVida, "CAVA!", "Cercles daurats que esclaten i treuen bombolles cap a tot arreu."),
        Final("Sommelier", "UNA GRAN RESERVA!", "taps"),

        A("Gelater", Quan.Sempre, "BOLES DE GELAT", "Ventalls de boles de gelat. Si et toquen, també et frenen."),
        A("Gelater", Quan.Sempre, "GELADA!", "Cercles que es glacen: fan mal, et frenen i deixen el terra glaçat."),
        A("Gelater", Quan.Sempre, "NINOTS DE NEU", "Planta ninots que et tiren boles. Trenca'ls tots abans que es fonguin i quedarà marejat."),
        A("Gelater", Quan.MitjaVida, "ESPIRAL DE GELATS", "Una espiral de gelats i, al final, tres boles grosses que esclaten en trossos."),
        Final("Gelater", "ERA GLACIAL!", "boles de gelat"),

        A("CriticaTV", Quan.Sempre, "LLUMS!", "Focus que s'encenen a prop teu. Si t'enxampen, fan mal i t'enlluernen."),
        A("CriticaTV", Quan.Sempre, "SOMRIU!", "T'apunta amb la càmera i dispara un flaix en forma de con. Surt de la línia."),
        A("CriticaTV", Quan.Sempre, "CONFETI", "Corones de confeti de colors que fan corba. Passa pels forats."),
        A("CriticaTV", Quan.Sempre, "APLAUDIMENTS!", "El públic baixa a la pista: clients que l'ajuden."),
        A("CriticaTV", Quan.Sempre, "REPOSICIÓ!", "Repeteix la prova d'un altre cap, i més de pressa."),
        A("CriticaTV", Quan.MitjaVida, "PRIMER PLA!", "Un focus que et persegueix i acaba esclatant. No paris de córrer fins al final."),
        Final("CriticaTV", "EN DIRECTE... I FINAL!", "confeti"),

        A("Fantasma", Quan.Sempre, "BUUUU!", "Es fa invisible, surt al teu costat i crida: fa mal i et frena. Aparta't quan reaparegui."),
        A("Fantasma", Quan.Sempre, "A TAULA!", "Ventalls de plats encantats que fan corba."),
        A("Fantasma", Quan.Sempre, "CLIENTS DE L'ALTRE MÓN!", "De vegades crida uns quants clients perquè l'ajudin."),
        A("Fantasma", Quan.MitjaVida, "SOM MOLTS, ARA!", "Surten dues còpies que et volten i també llancen plats. No es poden despatxar."),
        Final("Fantasma", "EL RESTAURANT ÉS MEU!", "plats"),
    };

    public static List<Atac> De(string cap)
    {
        var l = new List<Atac>();
        foreach (Atac a in Tots) if (a.cap == cap) l.Add(a);
        return l;
    }
}
