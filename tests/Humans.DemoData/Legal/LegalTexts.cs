using Humans.DemoData.Host;

namespace Humans.DemoData.Legal;

/// <summary>One published version of a document, in Spanish and in English and German.</summary>
internal sealed record LegalText(string Folder, string Change, string Es, string En, string De)
{
    public void Publish(PretendLegalRepository legal) => legal.Commit(Folder, Change, new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["es"] = Es,
        ["en"] = En,
        ["de"] = De,
    });
}

/// <summary>
/// The documents a volunteer signs, and the statutes the governance page shows. All invented, and short enough to read
/// on a screenshot.
/// </summary>
internal static class LegalTexts
{
    public static readonly LegalText Agreement = new("Volunteer/agreement", "First version",
        """
        # Acuerdo de voluntariado

        Colaboras con la asociación por voluntad propia y sin cobrar.

        1. Haces los turnos a los que te apuntas, o avisas con tiempo si no puedes.
        2. La asociación te asegura mientras colaboras.
        3. Puedes dejarlo cuando quieras.
        """,
        """
        # Volunteer agreement

        You help the association because you want to, and you are not paid.

        1. You do the shifts you sign up for, or say in good time that you can't.
        2. The association insures you while you help.
        3. You can stop whenever you want.
        """,
        """
        # Vereinbarung für Freiwillige

        Du hilfst dem Verein, weil du es möchtest, und wirst nicht bezahlt.

        1. Du übernimmst die Schichten, für die du dich einträgst, oder sagst rechtzeitig ab.
        2. Der Verein versichert dich, solange du hilfst.
        3. Du kannst jederzeit aufhören.
        """);

    public static readonly LegalText Conduct = new("Volunteer/conduct", "First version",
        """
        # Código de conducta

        - Pregunta antes de tocar, y antes de hacer una foto.
        - Cuida de quien no está bien y busca ayuda.
        - Llévate todo lo que traes.
        """,
        """
        # Code of conduct

        - Ask before you touch, and before you take a photo.
        - Look after whoever isn't well, and get help.
        - Take home everything you bring.
        """,
        """
        # Verhaltensregeln

        - Frag, bevor du jemanden berührst und bevor du ein Foto machst.
        - Kümmere dich um Menschen, denen es nicht gut geht, und hol Hilfe.
        - Nimm alles wieder mit, was du mitbringst.
        """);

    public static readonly LegalText NewConduct = new("Volunteer/conduct", "Says where to go when something happened",
        """
        # Código de conducta

        - Pregunta antes de tocar, y antes de hacer una foto.
        - Cuida de quien no está bien y busca ayuda.
        - Llévate todo lo que traes.

        ## Si ha pasado algo

        Habla con el equipo de consentimiento, de día o de noche. Decides tú qué pasa después.
        """,
        """
        # Code of conduct

        - Ask before you touch, and before you take a photo.
        - Look after whoever isn't well, and get help.
        - Take home everything you bring.

        ## If something happened

        Talk to the consent team, day or night. What happens next is up to you.
        """,
        """
        # Verhaltensregeln

        - Frag, bevor du jemanden berührst und bevor du ein Foto machst.
        - Kümmere dich um Menschen, denen es nicht gut geht, und hol Hilfe.
        - Nimm alles wieder mit, was du mitbringst.

        ## Wenn etwas passiert ist

        Sprich mit dem Consent-Team, Tag und Nacht. Was danach geschieht, entscheidest du.
        """);

    public static readonly LegalText Privacy = new("Volunteer/privacy", "First version",
        """
        # Política de privacidad

        Guardamos tu nombre, tu correo y lo que pones en tu perfil, para organizar el evento.

        - Tu nombre legal solo lo ve la junta.
        - Puedes descargar tus datos o pedir que los borremos.
        """,
        """
        # Privacy policy

        We keep your name, your email address and what you put in your profile, to organise the event.

        - Only the board sees your legal name.
        - You can download your data, or ask us to delete it.
        """,
        """
        # Datenschutzerklärung

        Wir speichern deinen Namen, deine E-Mail-Adresse und dein Profil, um die Veranstaltung zu organisieren.

        - Deinen amtlichen Namen sieht nur der Vorstand.
        - Du kannst deine Daten herunterladen oder löschen lassen.
        """);

    public static readonly LegalText NewPrivacy = new("Volunteer/privacy", "Names the insurance company",
        """
        # Política de privacidad

        Guardamos tu nombre, tu correo y lo que pones en tu perfil, para organizar el evento.

        - Tu nombre legal solo lo ven la junta y la aseguradora.
        - Puedes descargar tus datos o pedir que los borremos.
        - Borramos los datos de contacto de emergencia un mes después del evento.
        """,
        """
        # Privacy policy

        We keep your name, your email address and what you put in your profile, to organise the event.

        - Only the board and the insurance company see your legal name.
        - You can download your data, or ask us to delete it.
        - We delete emergency contacts one month after the event.
        """,
        """
        # Datenschutzerklärung

        Wir speichern deinen Namen, deine E-Mail-Adresse und dein Profil, um die Veranstaltung zu organisieren.

        - Deinen amtlichen Namen sehen nur der Vorstand und die Versicherung.
        - Du kannst deine Daten herunterladen oder löschen lassen.
        - Notfallkontakte löschen wir einen Monat nach der Veranstaltung.
        """);

    public static readonly LegalText Statutes = new("Estatutos", "As registered",
        """
        # Estatutos

        ## Artículo 1. Nombre y fines

        La asociación organiza encuentros artísticos sin ánimo de lucro, hechos por quienes participan en ellos.

        ## Artículo 5. Personas asociadas

        - **Voluntarios**: ayudan cuando quieren y pueden.
        - **Colaboradores**: se comprometen durante dos años.
        - **Asociados**: además, tienen voz y voto en la asamblea general.

        ## Artículo 8. Asamblea general

        La convoca la junta al menos una vez al año, con quince días de antelación. Las cuentas y el presupuesto se votan siempre.

        ## Artículo 10. Mayorías

        1. Los acuerdos se toman por mayoría simple.
        2. Si hay empate, decide quien preside la junta.
        3. Cambiar estos estatutos requiere dos tercios de los votos.

        ## Artículo 12. Votación

        La votación se cierra al terminar la asamblea. El voto es secreto.
        """,
        """
        # Statutes

        ## Article 1. Name and aims

        The association organises artistic gatherings, not for profit, made by the people who take part in them.

        ## Article 5. Members

        - **Volunteers** help when they want to and can.
        - **Colaboradores** commit for two years.
        - **Asociados** also speak and vote in the general assembly.

        ## Article 8. General assembly

        The board calls it at least once a year, with fifteen days' notice. The accounts and the budget are always voted on.

        ## Article 10. Majorities

        1. Decisions need a simple majority.
        2. In a tie, whoever chairs the board decides.
        3. Changing these statutes needs two thirds of the votes.

        ## Article 12. Voting

        Voting closes when the assembly ends. The vote is secret.
        """,
        """
        # Satzung

        ## Artikel 1. Name und Zweck

        Der Verein organisiert künstlerische Treffen ohne Gewinnabsicht, gemacht von denen, die daran teilnehmen.

        ## Artikel 5. Mitglieder

        - **Freiwillige** helfen, wann sie wollen und können.
        - **Colaboradores** verpflichten sich für zwei Jahre.
        - **Asociados** haben außerdem Rede- und Stimmrecht in der Generalversammlung.

        ## Artikel 8. Generalversammlung

        Der Vorstand beruft sie mindestens einmal im Jahr mit fünfzehn Tagen Frist ein. Über Abrechnung und Haushalt wird immer abgestimmt.

        ## Artikel 10. Mehrheiten

        1. Beschlüsse brauchen eine einfache Mehrheit.
        2. Bei Stimmengleichheit entscheidet, wer den Vorstand leitet.
        3. Eine Änderung dieser Satzung braucht zwei Drittel der Stimmen.

        ## Artikel 12. Abstimmung

        Die Abstimmung endet mit der Versammlung. Sie ist geheim.
        """);

    /// <summary>A repository as it stands today, for an app that opens on a story already told.</summary>
    public static PretendLegalRepository Published()
    {
        var legal = new PretendLegalRepository();
        foreach (var text in new[] { Agreement, NewConduct, NewPrivacy, Statutes })
            text.Publish(legal);
        return legal;
    }
}
