namespace SignChain.Web.Services;

/// <summary>One help topic: a title, paragraphs of explanation and a bulleted list of points.</summary>
public sealed record HelpDocument(string Title, string[] Paragraphs, string[] Points);

/// <summary>
/// The help topics, each in every supported language. A topic belongs to the page named by the part of its id before
/// the first dot, so the help panel can list the topics of the page on screen.
/// </summary>
public static class HelpTopics
{
    /// <summary>The start page.</summary>
    public const string Start = "start";

    /// <summary>The new chain page.</summary>
    public const string New = "new";

    /// <summary>The current chain page.</summary>
    public const string Editor = "editor";

    /// <summary>The blockchain introduction page.</summary>
    public const string Blockchain = "blockchain";

    private static readonly Dictionary<string, Localized<HelpDocument>> Documents = new(StringComparer.Ordinal)
    {
        ["blockchain"] = new(
            new("Blockchain", ["This page introduces the technology behind SignChain: hashes, signatures, consensus and timestamps. Read it from the top, or jump to a section from the contents."],
                ["Hashes link each block to the one before it, so a change can be detected.", "Signatures show who approved a block, and the policy says how many must."]),
            new("Blockchain", ["Diese Seite erklärt die Technik hinter SignChain: Hashes, Signaturen, Konsens und Zeitstempel. Lesen Sie von oben nach unten oder springen Sie über das Inhaltsverzeichnis zu einem Abschnitt."],
                ["Hashes verketten jeden Block mit dem vorherigen, daher fällt jede Änderung auf.", "Signaturen zeigen, wer einen Block gebilligt hat, und die Richtlinie legt fest, wie viele es sein müssen."]),
            new("Blockchain", ["Questa pagina presenta la tecnologia alla base di SignChain: hash, firme, consenso e marche temporali. Leggila dall'inizio oppure vai a una sezione dall'indice."],
                ["Gli hash collegano ogni blocco a quello precedente, quindi una modifica può essere rilevata.", "Le firme mostrano chi ha approvato un blocco, e la politica stabilisce quante firme servono."]),
            new("Blockchain", ["Cette page présente la technologie derrière SignChain : empreintes, signatures, consensus et horodatage. Lisez-la du début, ou accédez à une section depuis le sommaire."],
                ["Les empreintes relient chaque bloc au précédent : une modification peut donc être détectée.", "Les signatures indiquent qui a approuvé un bloc, et la politique fixe combien sont nécessaires."]),
            new("Blockchain", ["Esta página presenta la tecnología que hay detrás de SignChain: huellas, firmas, consenso y marcas de tiempo. Léala desde el principio o salte a una sección desde el índice."],
                ["Los hashes enlazan cada bloque con el anterior, así que un cambio puede detectarse.", "Las firmas muestran quién aprobó un bloque, y la política dice cuántas deben ser."]),
            new("Blokklánc", ["Ez az oldal a SignChain mögötti technológiát mutatja be: hasheket, aláírásokat, konszenzust és időbélyegeket. Olvassa elülről, vagy ugorjon a tartalomjegyzékből egy szakaszra."],
                ["A hashek minden blokkot az előzőhöz kapcsolnak, így a változtatás észrevehető.", "Az aláírások megmutatják, ki hagyott jóvá egy blokkot, a szabályzat pedig megadja, hányan kell."])),
        ["start"] = new(
            new("Start", ["SignChain keeps a chain of signed blocks. Each block is signed by enough members of the current policy and carries a timestamp. Anyone can check a chain block by block from the downloaded .signchain file, without trusting this server."],
                ["Create: start a new chain with its members, thresholds and rules.", "Open: load a .signchain file that someone shared with you.", "Current chain: the chain open in this browser tab, once a chain is open."]),
            new("Start", ["SignChain speichert eine Kette aus signierten Blöcken. Jeder Block wird von genügend Mitgliedern der aktuellen Richtlinie signiert und trägt einen Zeitstempel. Jeder kann eine Kette Block für Block anhand der heruntergeladenen .signchain-Datei prüfen, ohne diesem Server zu vertrauen."],
                ["Erstellen: Starten Sie eine neue Kette mit ihren Mitgliedern, Schwellenwerten und Regeln.", "Öffnen: Laden Sie eine .signchain-Datei, die Ihnen jemand geschickt hat.", "Aktuelle Kette: Die Kette, die in diesem Browser-Tab geöffnet ist, sobald eine Kette geöffnet ist."]),
            new("Start", ["SignChain gestisce una catena di blocchi firmati. Ogni blocco è firmato da un numero sufficiente di membri della politica attuale e contiene una marca temporale. Chiunque può verificare una catena blocco per blocco a partire dal file .signchain scaricato, senza doversi fidare di questo server."],
                ["Crea: avvia una nuova catena con i suoi membri, le sue soglie e le sue regole.", "Apri: carica un file .signchain che qualcuno ti ha inviato.", "Catena corrente: la catena aperta in questa scheda del browser, quando una catena è aperta."]),
            new("Accueil", ["SignChain gère une chaîne de blocs signés. Chaque bloc est signé par assez de membres de la politique en vigueur et porte un horodatage. Chacun peut vérifier une chaîne bloc par bloc à partir du fichier .signchain téléchargé, sans faire confiance à ce serveur."],
                ["Créer : démarrez une nouvelle chaîne avec ses membres, ses seuils et ses règles.", "Ouvrir : chargez un fichier .signchain qu'une personne vous a transmis.", "Chaîne actuelle : la chaîne ouverte dans cet onglet, une fois qu'une chaîne est ouverte."]),
            new("Inicio", ["SignChain gestiona una cadena de bloques firmados. Cada bloque lo firma un número suficiente de miembros de la política vigente y lleva una marca de tiempo. Cualquiera puede comprobar una cadena bloque a bloque a partir del archivo .signchain descargado, sin confiar en este servidor."],
                ["Crear: inicie una cadena nueva con sus miembros, umbrales y reglas.", "Abrir: cargue un archivo .signchain que alguien le haya compartido.", "Cadena actual: la cadena abierta en esta pestaña del navegador, una vez abierta una cadena."]),
            new("Kezdőlap", ["A SignChain aláírt blokkokból álló láncot kezel. Minden blokkot a jelenlegi szabályzat elegendő számú tagja ír alá, és időbélyeg tartozik hozzá. Bárki ellenőrizheti a láncot blokkonként a letöltött .signchain fájlból, a szerverben való bizalom nélkül."],
                ["Létrehozás: új lánc indítása tagokkal, küszöbértékekkel és szabályokkal.", "Megnyitás: másoktól kapott .signchain fájl betöltése.", "Aktuális lánc: a böngészőlapon megnyitott lánc, amint van megnyitott lánc."])),
        ["start.open"] = new(
            new("Open a chain", ["Opening a file checks the whole chain block by block before it opens. A chain that fails a check is refused, and nothing is opened."],
                ["The expected genesis hash is optional. If you enter one from a trusted source, the chain is refused unless it starts from that block.", "Opening a file replaces the chain open in this tab. Changes that are not downloaded are discarded after you confirm."]),
            new("Kette öffnen", ["Beim Öffnen einer Datei wird die gesamte Kette Block für Block geprüft, bevor sie geöffnet wird. Eine Kette, die eine Prüfung nicht besteht, wird abgelehnt, und es wird nichts geöffnet."],
                ["Der erwartete Genesis-Hash ist optional. Wenn Sie einen aus einer vertrauenswürdigen Quelle eingeben, wird die Kette abgelehnt, sofern sie nicht mit diesem Block beginnt.", "Das Öffnen einer Datei ersetzt die Kette in diesem Tab. Nicht heruntergeladene Änderungen werden nach Ihrer Bestätigung verworfen."]),
            new("Aprire una catena", ["Aprendo un file, l'intera catena viene verificata blocco per blocco prima di essere aperta. Una catena che non supera la verifica viene rifiutata e non viene aperto nulla."],
                ["L'hash genesi previsto è facoltativo. Se ne inserisci uno ricavato da una fonte attendibile, la catena viene rifiutata a meno che non inizi da quel blocco.", "Aprire un file sostituisce la catena aperta in questa scheda. Le modifiche non scaricate vengono eliminate dopo la tua conferma."]),
            new("Ouvrir une chaîne", ["L'ouverture d'un fichier vérifie toute la chaîne bloc par bloc avant de l'ouvrir. Une chaîne qui échoue à une vérification est refusée, et rien n'est ouvert."],
                ["L'empreinte genèse attendue est facultative. Si vous en saisissez une obtenue auprès d'une source fiable, la chaîne est refusée sauf si elle commence par ce bloc.", "Ouvrir un fichier remplace la chaîne ouverte dans cet onglet. Les modifications non téléchargées sont supprimées après votre confirmation."]),
            new("Abrir una cadena", ["Al abrir un archivo se comprueba toda la cadena bloque a bloque antes de abrirla. Una cadena que no supere una comprobación se rechaza y no se abre nada."],
                ["El hash génesis previsto es opcional. Si introduce uno obtenido de una fuente de confianza, la cadena se rechaza salvo que empiece por ese bloque.", "Abrir un archivo sustituye la cadena abierta en esta pestaña. Los cambios no descargados se descartan después de confirmarlo."]),
            new("Lánc megnyitása", ["Fájl megnyitásakor a teljes láncot blokkonként ellenőrzi a rendszer, mielőtt megnyitja. A nem átmenő láncot elutasítja, és semmi sem nyílik meg."],
                ["A várt genezis-hash opcionális. Ha megbízható forrásból származó hash-t ad meg, a lánc csak akkor fogadható el, ha ettől a blokktól indul.", "Fájl megnyitása az ezen a lapon nyitott láncot cseréli le. A le nem töltött módosításokat a megerősítés után eldobjuk."])),

        ["new"] = new(
            new("New chain", ["A new chain starts with a genesis block. It defines the first policy and the chain rules, and P members sign it. The keys of the members are generated for you. You can download them or keep them in this browser."],
                ["Fill in the form from top to bottom. Create stays disabled until the thresholds and chain rules are consistent.", "After creating the chain, save the keys before anything else. The chain does not store private keys."]),
            new("Neue Kette", ["Eine neue Kette beginnt mit einem Genesis-Block. Er legt die erste Richtlinie und die Kettenregeln fest und wird von P Mitgliedern signiert. Die Schlüssel der Mitglieder werden für Sie erzeugt. Sie können sie herunterladen oder in diesem Browser speichern."],
                ["Füllen Sie das Formular von oben nach unten aus. Erstellen bleibt deaktiviert, solange die Schwellenwerte und Kettenregeln nicht zueinander passen.", "Speichern Sie nach dem Erstellen zuerst die Schlüssel. Die Kette speichert keine privaten Schlüssel."]),
            new("Nuova catena", ["Una nuova catena inizia con un blocco genesi. Esso definisce la prima politica e le regole della catena ed è firmato da P membri. Le chiavi dei membri vengono generate per te. Puoi scaricarle oppure conservarle in questo browser."],
                ["Compila il modulo dall'alto verso il basso. Crea resta disattivato finché soglie e regole della catena non sono coerenti.", "Dopo aver creato la catena, salva prima di tutto le chiavi. La catena non memorizza le chiavi private."]),
            new("Nouvelle chaîne", ["Une nouvelle chaîne commence par un bloc genèse. Il définit la première politique et les règles de la chaîne, et il est signé par P membres. Les clés des membres sont générées pour vous. Vous pouvez les télécharger ou les conserver dans ce navigateur."],
                ["Remplissez le formulaire de haut en bas. Le bouton Créer reste désactivé tant que les seuils et les règles de la chaîne ne sont pas cohérents.", "Une fois la chaîne créée, enregistrez les clés avant toute autre action. La chaîne ne stocke pas les clés privées."]),
            new("Nueva cadena", ["Una cadena nueva empieza con un bloque génesis. Define la primera política y las reglas de la cadena, y lo firman P miembros. Las claves de los miembros se generan por usted. Puede descargarlas o guardarlas en este navegador."],
                ["Rellene el formulario de arriba abajo. Crear permanece deshabilitado mientras los umbrales y las reglas de la cadena no sean coherentes.", "Tras crear la cadena, guarde antes que nada las claves. La cadena no guarda claves privadas."]),
            new("Új lánc", ["Az új lánc genezisblokkal indul. Ez határozza meg az első szabályzatot és a lánc szabályait, és P tag írja alá. A tagok kulcsait a rendszer generálja. Letölthetők, vagy ebben a böngészőben is megőrizhetők."],
                ["Töltse ki az űrlapot felülről lefelé. A Létrehozás gomb addig inaktív, amíg a küszöbértékek és a lánc szabályai nem ellentmondásmentesek.", "A lánc létrehozása után először a kulcsokat mentse el. A lánc nem tárol privát kulcsokat."])),
        ["new.chain"] = new(
            new("File name and algorithm", ["The file name is used when you download the chain. The .signchain extension is added if it is missing.", "The signature algorithm is used for the keys of all members in the genesis block."],
                ["ML-DSA-65 is the default. It resists quantum computers. ECDSA P-256 is classical, so choose it only on purpose."]),
            new("Dateiname und Algorithmus", ["Der Dateiname wird beim Herunterladen der Kette verwendet. Die Endung .signchain wird ergänzt, falls sie fehlt.", "Der Signaturalgorithmus gilt für die Schlüssel aller Mitglieder im Genesis-Block."],
                ["ML-DSA-65 ist die Voreinstellung und resistent gegen Quantencomputer. ECDSA P-256 ist klassisch und sollte nur bewusst gewählt werden."]),
            new("Nome del file e algoritmo", ["Il nome del file viene usato quando scarichi la catena. L'estensione .signchain viene aggiunta se manca.", "L'algoritmo di firma vale per le chiavi di tutti i membri nel blocco genesi."],
                ["ML-DSA-65 è l'impostazione predefinita e resiste ai computer quantistici. ECDSA P-256 è classico, quindi scegliolo solo consapevolmente."]),
            new("Nom du fichier et algorithme", ["Le nom du fichier sert lors du téléchargement de la chaîne. L'extension .signchain est ajoutée si elle manque.", "L'algorithme de signature s'applique aux clés de tous les membres dans le bloc genèse."],
                ["ML-DSA-65 est la valeur par défaut et résiste à l'informatique quantique. ECDSA P-256 est classique : ne le choisissez qu'en connaissance de cause."]),
            new("Nombre del archivo y algoritmo", ["El nombre del archivo se usa al descargar la cadena. Se añade la extensión .signchain si falta.", "El algoritmo de firma se aplica a las claves de todos los miembros del bloque génesis."],
                ["ML-DSA-65 es el valor predeterminado y resiste a la computación cuántica. ECDSA P-256 es clásico, así que elíjalo solo a propósito."]),
            new("Fájlnév és algoritmus", ["A fájlnév a lánc letöltésekor használatos. Ha hiányzik, a .signchain kiterjesztés hozzáadódik.", "Az aláírási algoritmus a genezisblokkban szereplő összes tag kulcsaira vonatkozik."],
                ["Az ML-DSA-65 az alapértelmezett, és ellenáll a kvantumszámítógépeknek. Az ECDSA P-256 klasszikus, ezért csak tudatosan válassza."])),
        ["new.members"] = new(
            new("Members (M)", ["M is the number of members. Each member has its own signing key, and the chain starts with M members."],
                ["The number must lie between the chain's minimum and maximum member count.", "A member's ID is the fingerprint of its public key."]),
            new("Mitglieder (M)", ["M ist die Anzahl der Mitglieder. Jedes Mitglied hat einen eigenen Signaturschlüssel, und die Kette beginnt mit M Mitgliedern."],
                ["Die Anzahl muss zwischen der Mindest- und der Höchstanzahl Mitglieder der Kette liegen.", "Die Kennung eines Mitglieds ist der Fingerabdruck seines öffentlichen Schlüssels."]),
            new("Membri (M)", ["M è il numero di membri. Ogni membro ha una propria chiave di firma, e la catena inizia con M membri."],
                ["Il numero deve essere compreso tra il minimo e il massimo di membri consentiti dalla catena.", "L'ID di un membro è l'impronta della sua chiave pubblica."]),
            new("Membres (M)", ["M est le nombre de membres. Chaque membre possède sa propre clé de signature, et la chaîne commence avec M membres."],
                ["Le nombre doit se situer entre le nombre minimal et le nombre maximal de membres autorisés par la chaîne.", "L'identifiant d'un membre est l'empreinte de sa clé publique."]),
            new("Miembros (M)", ["M es el número de miembros. Cada miembro tiene su propia clave de firma, y la cadena empieza con M miembros."],
                ["El número debe estar entre el mínimo y el máximo de miembros de la cadena.", "El identificador de un miembro es la huella de su clave pública."]),
            new("Tagok (M)", ["M a tagok száma. Minden tagnak saját aláírókulcsa van, a lánc M taggal indul."],
                ["A számnak a lánc minimális és maximális tagszáma közé kell esnie.", "A tag azonosítója a nyilvános kulcsának ujjlenyomata."])),
        ["new.thresholds"] = new(
            new("Thresholds N and P", ["N is the number of signatures a data block needs. P is the number a policy block needs. P must be higher than N.", "Both N and P must be a strict majority of M. Then any two quorums overlap."],
                ["Example with M = 3: N = 2 and P = 3 satisfy the rules."]),
            new("Schwellenwerte N und P", ["N ist die Anzahl der Signaturen, die ein Datenblock braucht. P ist die Anzahl für einen Richtlinienblock. P muss größer als N sein.", "Sowohl N als auch P müssen eine strikte Mehrheit von M sein. Dann überschneiden sich zwei beliebige Quoren immer."],
                ["Beispiel mit M = 3: N = 2 und P = 3 erfüllen die Regeln."]),
            new("Soglie N e P", ["N è il numero di firme necessarie per un blocco di dati. P è il numero necessario per un blocco di politica. P deve essere maggiore di N.", "Sia N sia P devono essere una maggioranza assoluta di M. In questo modo due quorum qualsiasi si sovrappongono sempre."],
                ["Esempio con M = 3: N = 2 e P = 3 rispettano le regole."]),
            new("Seuils N et P", ["N est le nombre de signatures requises pour un bloc de données. P est le nombre requis pour un bloc de politique. P doit être supérieur à N.", "N et P doivent être chacun une majorité stricte de M. Ainsi, deux quorums quelconques se recoupent toujours."],
                ["Exemple avec M = 3 : N = 2 et P = 3 respectent les règles."]),
            new("Umbrales N y P", ["N es el número de firmas que necesita un bloque de datos. P es el número que necesita un bloque de política. P debe ser mayor que N.", "Tanto N como P deben ser una mayoría estricta de M. Así, dos quórums cualesquiera siempre se solapan."],
                ["Ejemplo con M = 3: N = 2 y P = 3 cumplen las reglas."]),
            new("N és P küszöbérték", ["Az N az adatblokkhoz szükséges aláírások száma. A P a szabályzatblokkhoz szükséges szám. A P nagyobb kell legyen N-nél.", "Az N-nek és a P-nek is M szigorú többségének kell lennie. Így bármely két kvórum átfedi egymást."],
                ["Példa M = 3 esetén: N = 2 és P = 3 megfelel a szabályoknak."])),
        ["new.rules"] = new(
            new("Chain rules", ["The chain rules are fixed in the genesis block. Policy blocks cannot change them later."],
                ["Min and max members limit how many members the chain may have over time.", "Min threshold is the lowest value N may take.", "Max changes per policy block limits how many changes one policy block may make. Changing the allowed algorithms counts as one change."]),
            new("Kettenregeln", ["Die Kettenregeln werden im Genesis-Block festgelegt. Richtlinienblöcke können sie später nicht ändern."],
                ["Mindest- und Höchstanzahl Mitglieder begrenzen, wie viele Mitglieder die Kette im Laufe der Zeit haben darf.", "Der Mindest-Schwellenwert ist der kleinste Wert, den N annehmen darf.", "Maximale Änderungen pro Richtlinienblock begrenzen, wie viele Änderungen ein Richtlinienblock vornehmen darf. Eine Änderung der erlaubten Algorithmen zählt als eine Änderung."]),
            new("Regole della catena", ["Le regole della catena sono fissate nel blocco genesi. I blocchi di politica non possono modificarle in seguito."],
                ["Il minimo e il massimo di membri limitano quanti membri la catena può avere nel tempo.", "La soglia minima è il valore più basso che N può assumere.", "Le modifiche massime per blocco di politica limitano quante modifiche può apportare un blocco di politica. Cambiare gli algoritmi consentiti conta come una modifica."]),
            new("Règles de la chaîne", ["Les règles de la chaîne sont fixées dans le bloc genèse. Les blocs de politique ne peuvent pas les modifier ensuite."],
                ["Les minimum et maximum de membres limitent le nombre de membres que la chaîne peut compter au fil du temps.", "Le seuil minimum est la plus petite valeur que N peut prendre.", "Le nombre maximal de modifications par bloc de politique limite les changements qu'un bloc peut effectuer. Modifier les algorithmes autorisés compte pour une modification."]),
            new("Reglas de la cadena", ["Las reglas de la cadena se fijan en el bloque génesis. Los bloques de política no pueden cambiarlas después."],
                ["El mínimo y el máximo de miembros limitan cuántos miembros puede tener la cadena con el tiempo.", "El umbral mínimo es el valor más bajo que puede tomar N.", "Los cambios máximos por bloque de política limitan cuántos cambios puede hacer un bloque de política. Cambiar los algoritmos permitidos cuenta como un cambio."]),
            new("A lánc szabályai", ["A lánc szabályait a genezisblokk rögzíti. A szabályzatblokkok később nem módosíthatják őket."],
                ["A minimális és maximális tagszám korlátozza, hány tagja lehet a láncnak idővel.", "A minimális küszöbérték az a legkisebb érték, amelyet N felvehet.", "A szabályzatblokkonkénti maximális változás korlátozza, hány változtatást végezhet egy szabályzatblokk. Az engedélyezett algoritmusok módosítása egy változásnak számít."])),
        ["new.keys"] = new(
            new("Save the keys", ["The keys sign the blocks. The chain does not store private keys, so a key that is lost cannot be recovered from the chain."],
                ["Download the ZIP file or the separate .signkey files, or keep the keys in this browser.", "Keys kept in this browser are encrypted with your passphrase. Without it they cannot be used, and they are deleted when the browser data is cleared. Download them too if they must survive that."]),
            new("Schlüssel speichern", ["Die Schlüssel signieren die Blöcke. Die Kette speichert keine privaten Schlüssel. Ein verlorener Schlüssel lässt sich daher nicht aus der Kette wiederherstellen."],
                ["Laden Sie die ZIP-Datei oder die einzelnen .signkey-Dateien herunter oder speichern Sie die Schlüssel in diesem Browser.", "In diesem Browser gespeicherte Schlüssel sind mit Ihrer Passphrase verschlüsselt. Ohne sie lassen sie sich nicht verwenden, und sie werden gelöscht, wenn die Browserdaten gelöscht werden. Laden Sie sie zusätzlich herunter, wenn sie das überstehen müssen."]),
            new("Salvare le chiavi", ["Le chiavi firmano i blocchi. La catena non memorizza le chiavi private, quindi una chiave persa non può essere recuperata dalla catena."],
                ["Scarica il file ZIP o i singoli file .signkey, oppure conserva le chiavi in questo browser.", "Le chiavi conservate in questo browser sono cifrate con la tua passphrase. Senza di essa non possono essere usate, e vengono eliminate quando si cancellano i dati del browser. Scaricale anche se devono sopravvivere a questo."]),
            new("Enregistrer les clés", ["Les clés signent les blocs. La chaîne ne stocke pas les clés privées : une clé perdue ne peut donc pas être récupérée depuis la chaîne."],
                ["Téléchargez le fichier ZIP ou les fichiers .signkey séparés, ou conservez les clés dans ce navigateur.", "Les clés conservées dans ce navigateur sont chiffrées avec votre phrase secrète. Sans elle, elles ne peuvent pas être utilisées, et elles sont supprimées lorsque les données du navigateur sont effacées. Téléchargez-les aussi si elles doivent survivre à cela."]),
            new("Guardar las claves", ["Las claves firman los bloques. La cadena no guarda claves privadas, así que una clave perdida no se puede recuperar desde la cadena."],
                ["Descargue el archivo ZIP o los archivos .signkey por separado, o guarde las claves en este navegador.", "Las claves guardadas en este navegador están cifradas con su frase de contraseña. Sin ella no se pueden usar, y se borran al limpiar los datos del navegador. Descárguelas también si deben sobrevivir a eso."]),
            new("Kulcsok mentése", ["A kulcsok írják alá a blokkokat. A lánc nem tárol privát kulcsokat, ezért az elveszett kulcs a láncból nem állítható vissza."],
                ["Töltse le a ZIP fájlt vagy az egyes .signkey fájlokat, vagy őrizze meg a kulcsokat ebben a böngészőben.", "Az ebben a böngészőben megőrzött kulcsok a jelmondatával vannak titkosítva. Jelmondat nélkül nem használhatók, a böngészőadatok törlésekor pedig elvesznek. Ha ezt túl kell élniük, töltse le őket is."])),

        ["editor"] = new(
            new("Current chain", ["This page shows the chain open in this browser tab: its status, policy, signing keys and blocks. Here you can add data blocks and change the policy."],
                ["Changes stay in this tab until you download the chain.", "Closing the chain discards the changes that are not downloaded."]),
            new("Aktuelle Kette", ["Diese Seite zeigt die Kette, die in diesem Browser-Tab geöffnet ist: ihren Status, die Richtlinie, die Signaturschlüssel und die Blöcke. Hier können Sie Datenblöcke hinzufügen und die Richtlinie ändern."],
                ["Änderungen bleiben in diesem Tab, bis Sie die Kette herunterladen.", "Beim Schließen der Kette gehen Änderungen verloren, die nicht heruntergeladen wurden."]),
            new("Catena corrente", ["Questa pagina mostra la catena aperta in questa scheda del browser: stato, politica, chiavi di firma e blocchi. Qui puoi aggiungere blocchi di dati e modificare la politica."],
                ["Le modifiche restano in questa scheda finché non scarichi la catena.", "Chiudendo la catena si eliminano le modifiche non scaricate."]),
            new("Chaîne actuelle", ["Cette page affiche la chaîne ouverte dans cet onglet : son état, sa politique, ses clés de signature et ses blocs. Vous pouvez y ajouter des blocs de données et modifier la politique."],
                ["Les modifications restent dans cet onglet jusqu'à ce que vous téléchargiez la chaîne.", "Fermer la chaîne supprime les modifications non téléchargées."]),
            new("Cadena actual", ["Esta página muestra la cadena abierta en esta pestaña: su estado, su política, sus claves de firma y sus bloques. Aquí puede añadir bloques de datos y cambiar la política."],
                ["Los cambios se quedan en esta pestaña hasta que descargue la cadena.", "Cerrar la cadena descarta los cambios no descargados."]),
            new("Aktuális lánc", ["Ez az oldal a böngészőlapon megnyitott láncot mutatja: állapotát, szabályzatát, aláírókulcsait és blokkjait. Itt adhat hozzá adatblokkokat, és módosíthatja a szabályzatot."],
                ["A módosítások ebben a lapban maradnak, amíg le nem tölti a láncot.", "A lánc bezárása eldobja a le nem töltött módosításokat."])),
        ["editor.status"] = new(
            new("Status and integrity", ["The status shows the number of blocks, the members, the thresholds N and P, and whether every block and signature checks out."],
                ["Tip is the hash of the last block. Genesis is the hash of block 0. Compare the genesis hash with one from a trusted source.", "Integrity shows Valid only when every block, signature and timestamp checks out."]),
            new("Status und Integrität", ["Der Status zeigt die Anzahl der Blöcke, die Mitglieder, die Schwellenwerte N und P und ob jeder Block und jede Signatur geprüft ist."],
                ["Spitze ist der Hash des letzten Blocks, Genesis der Hash von Block 0. Vergleichen Sie den Genesis-Hash mit einem aus einer vertrauenswürdigen Quelle.", "Die Integrität zeigt Gültig nur, wenn jeder Block, jede Signatur und jeder Zeitstempel geprüft ist."]),
            new("Stato e integrità", ["Lo stato mostra il numero di blocchi, i membri, le soglie N e P e se ogni blocco e ogni firma sono corretti."],
                ["Punta è l'hash dell'ultimo blocco, genesi quello del blocco 0. Confronta l'hash genesi con uno ricavato da una fonte attendibile.", "L'integrità mostra Valida solo se ogni blocco, firma e marca temporale è corretto."]),
            new("État et intégrité", ["L'état affiche le nombre de blocs, les membres, les seuils N et P, et indique si chaque bloc et chaque signature sont corrects."],
                ["Pointe est l'empreinte du dernier bloc, genèse celle du bloc 0. Comparez l'empreinte genèse à une empreinte obtenue auprès d'une source fiable.", "L'intégrité n'affiche Valide que si chaque bloc, signature et horodatage est correct."]),
            new("Estado e integridad", ["El estado muestra el número de bloques, los miembros, los umbrales N y P, y si cada bloque y cada firma son correctos."],
                ["Punta es el hash del último bloque, génesis el del bloque 0. Compare el hash génesis con uno de una fuente de confianza.", "La integridad muestra Válida solo si cada bloque, firma y marca de tiempo es correcto."]),
            new("Állapot és integritás", ["Az állapot megmutatja a blokkok számát, a tagokat, az N és P küszöbértéket, és azt, hogy minden blokk és aláírás rendben van-e."],
                ["A csúcs az utolsó blokk hash-e, a genezis a 0. blokké. Hasonlítsa össze a genezis-hash-t megbízható forrásból származóval.", "Az integritás csak akkor mutat Érvényes állapotot, ha minden blokk, aláírás és időbélyeg rendben van."])),
        ["editor.policy"] = new(
            new("Policy and members", ["The policy lists the members, their algorithms and fingerprints, and the thresholds N and P in effect."],
                ["Key loaded shows Yes for each member whose signing key you have loaded in this tab."]),
            new("Richtlinie und Mitglieder", ["Die Richtlinie listet die Mitglieder mit ihren Algorithmen und Fingerabdrücken sowie die geltenden Schwellenwerte N und P auf."],
                ["Schlüssel geladen zeigt Ja für jedes Mitglied, dessen Signaturschlüssel Sie in diesem Tab geladen haben."]),
            new("Politica e membri", ["La politica elenca i membri con i loro algoritmi e le loro impronte, e le soglie N e P in vigore."],
                ["Chiave caricata mostra Sì per ogni membro la cui chiave di firma hai caricato in questa scheda."]),
            new("Politique et membres", ["La politique liste les membres avec leurs algorithmes et leurs empreintes, ainsi que les seuils N et P en vigueur."],
                ["Clé chargée affiche Oui pour chaque membre dont vous avez chargé la clé de signature dans cet onglet."]),
            new("Política y miembros", ["La política enumera los miembros con sus algoritmos y huellas, y los umbrales N y P vigentes."],
                ["Clave cargada muestra Sí en cada miembro cuya clave de firma haya cargado en esta pestaña."]),
            new("Szabályzat és tagok", ["A szabályzat felsorolja a tagokat az algoritmusaikkal és ujjlenyomataikkal, valamint a hatályos N és P küszöbértéket."],
                ["A Kulcs betöltve oszlop Igen értéket mutat minden olyan tagnál, akinek aláírókulcsát betöltötte ebben a lapon."])),
        ["editor.keys"] = new(
            new("Signing keys", ["A block is signed only with the keys you load. Upload the .signkey files of the members who sign, or use a key kept in this browser."],
                ["Loaded keys are held in memory only and are never written into the chain.", "A loaded key that is not a member of the current policy is listed, but it is not used.", "Keys kept in this browser can be used or removed here."]),
            new("Signaturschlüssel", ["Ein Block wird nur mit den Schlüsseln signiert, die Sie laden. Laden Sie die .signkey-Dateien der signierenden Mitglieder hoch oder verwenden Sie einen in diesem Browser gespeicherten Schlüssel."],
                ["Geladene Schlüssel werden nur im Arbeitsspeicher gehalten und niemals in die Kette geschrieben.", "Ein geladener Schlüssel, der kein Mitglied der aktuellen Richtlinie ist, wird angezeigt, aber nicht verwendet.", "In diesem Browser gespeicherte Schlüssel können hier verwendet oder entfernt werden."]),
            new("Chiavi di firma", ["Un blocco viene firmato solo con le chiavi che carichi. Carica i file .signkey dei membri che firmano, oppure usa una chiave conservata in questo browser."],
                ["Le chiavi caricate restano solo in memoria e non vengono mai scritte nella catena.", "Una chiave caricata che non è membro della politica attuale viene elencata, ma non viene usata.", "Le chiavi conservate in questo browser si possono usare o rimuovere qui."]),
            new("Clés de signature", ["Un bloc n'est signé qu'avec les clés que vous chargez. Importez les fichiers .signkey des membres qui signent, ou utilisez une clé conservée dans ce navigateur."],
                ["Les clés chargées ne restent qu'en mémoire et ne sont jamais écrites dans la chaîne.", "Une clé chargée qui n'est pas membre de la politique en vigueur est listée, mais elle n'est pas utilisée.", "Les clés conservées dans ce navigateur peuvent être utilisées ou supprimées ici."]),
            new("Claves de firma", ["Un bloque solo se firma con las claves que cargue. Suba los archivos .signkey de los miembros que firman, o use una clave guardada en este navegador."],
                ["Las claves cargadas se mantienen solo en memoria y nunca se escriben en la cadena.", "Una clave cargada que no es miembro de la política vigente aparece en la lista, pero no se usa.", "Las claves guardadas en este navegador se pueden usar o quitar aquí."]),
            new("Aláírókulcsok", ["Blokkot csak a betöltött kulcsokkal írunk alá. Töltse fel az aláíró tagok .signkey fájljait, vagy használjon a böngészőben megőrzött kulcsot."],
                ["A betöltött kulcsok csak a memóriában maradnak, és soha nem kerülnek a láncba.", "A betöltött kulcs, amely nem tagja a jelenlegi szabályzatnak, listázódik, de nem használódik.", "Az ebben a böngészőben megőrzött kulcsok itt használhatók vagy eltávolíthatók."])),
        ["editor.blocks"] = new(
            new("Blocks and time sources", ["The table lists every block. View shows a block's file name, its payload and the members who signed it."],
                ["Kind: data blocks carry payloads; policy blocks change the members or the thresholds.", "This device: a service on this device issued the time stamp, so no third party vouches for the time.", "Third party: a time-stamping service other than this device issued it."]),
            new("Blöcke und Zeitquellen", ["Die Tabelle listet jeden Block auf. Anzeigen zeigt den Dateinamen eines Blocks, seine Nutzlast und die Mitglieder, die ihn signiert haben."],
                ["Art: Datenblöcke enthalten Nutzlasten; Richtlinienblöcke ändern die Mitglieder oder die Schwellenwerte.", "Dieses Gerät: Ein Dienst auf diesem Gerät hat den Zeitstempel ausgestellt, daher bürgt keine dritte Partei für die Zeit.", "Dritte Partei: Den Zeitstempel hat ein anderer Zeitstempeldienst als dieses Gerät ausgestellt."]),
            new("Blocchi e fonti dell'ora", ["La tabella elenca ogni blocco. Visualizza mostra il nome del file di un blocco, il suo payload e i membri che lo hanno firmato."],
                ["Tipo: i blocchi di dati contengono payload; i blocchi di politica modificano membri o soglie.", "Questo dispositivo: la marca temporale è stata emessa da un servizio di questo dispositivo, quindi nessuna terza parte garantisce l'ora.", "Terza parte: la marca temporale è stata emessa da un servizio diverso da questo dispositivo."]),
            new("Blocs et sources de l'heure", ["Le tableau liste chaque bloc. Afficher montre le nom de fichier d'un bloc, sa charge utile et les membres qui l'ont signé."],
                ["Type : les blocs de données contiennent des charges utiles ; les blocs de politique modifient les membres ou les seuils.", "Cet appareil : l'horodatage a été émis par un service de cet appareil, donc aucun tiers ne garantit l'heure.", "Tiers : l'horodatage a été émis par un service d'horodatage autre que cet appareil."]),
            new("Bloques y fuentes de tiempo", ["La tabla enumera cada bloque. Ver muestra el nombre de archivo de un bloque, su carga y los miembros que lo firmaron."],
                ["Tipo: los bloques de datos contienen cargas; los bloques de política cambian los miembros o los umbrales.", "Este dispositivo: un servicio de este dispositivo emitió la marca de tiempo, así que ningún tercero garantiza la hora.", "Tercero: la marca de tiempo la emitió un servicio distinto de este dispositivo."]),
            new("Blokkok és időforrások", ["A táblázat minden blokkot felsorol. A Megtekintés a blokk fájlnevét, tartalmát és aláíróit mutatja."],
                ["Típus: az adatblokkok tartalmat hordoznak; a szabályzatblokkok a tagokat vagy a küszöbértékeket módosítják.", "Ez az eszköz: az időbélyeget az eszközön futó szolgáltatás állította ki, így az időt semmilyen harmadik fél nem igazolja.", "Harmadik fél: az időbélyeget az eszköztől eltérő időbélyegző szolgáltatás állította ki."])),
        ["editor.sign"] = new(
            new("Add a data block", ["A data block holds a text or a file. It is signed with the loaded keys of the current members, and then it is time stamped."],
                ["Sign and append is enabled once enough loaded keys belong to members. For a data block that is N.", "A file keeps its exact bytes. Its name is signed with the block."]),
            new("Datenblock hinzufügen", ["Ein Datenblock enthält einen Text oder eine Datei. Er wird mit den geladenen Schlüsseln der aktuellen Mitglieder signiert und danach mit einem Zeitstempel versehen."],
                ["Signieren und anhängen ist verfügbar, sobald genügend geladene Schlüssel zu Mitgliedern gehören. Für einen Datenblock sind das N.", "Eine Datei bleibt mit ihren exakten Bytes erhalten. Ihr Name wird mit dem Block signiert."]),
            new("Aggiungere un blocco di dati", ["Un blocco di dati contiene un testo o un file. Viene firmato con le chiavi caricate dei membri attuali e poi riceve una marca temporale."],
                ["Firma e aggiungi è attivo quando le chiavi caricate appartenenti a membri sono sufficienti. Per un blocco di dati sono N.", "Un file viene conservato con i suoi byte esatti. Il suo nome viene firmato insieme al blocco."]),
            new("Ajouter un bloc de données", ["Un bloc de données contient un texte ou un fichier. Il est signé avec les clés chargées des membres actuels, puis horodaté."],
                ["Signer et ajouter est disponible dès que suffisamment de clés chargées appartiennent à des membres. Pour un bloc de données, il en faut N.", "Un fichier est conservé avec ses octets exacts. Son nom est signé avec le bloc."]),
            new("Añadir un bloque de datos", ["Un bloque de datos contiene un texto o un archivo. Se firma con las claves cargadas de los miembros actuales y después recibe una marca de tiempo."],
                ["Firmar y añadir se habilita cuando suficientes claves cargadas pertenecen a miembros. Para un bloque de datos son N.", "Un archivo se conserva con sus bytes exactos. Su nombre se firma junto con el bloque."]),
            new("Adatblokk hozzáadása", ["Az adatblokk szöveget vagy fájlt tartalmaz. A jelenlegi tagok betöltött kulcsaival írjuk alá, majd időbélyeget kap."],
                ["Az aláírás és hozzáfűzés akkor érhető el, ha elegendő betöltött kulcs tartozik tagokhoz. Adatblokk esetén ez N.", "A fájl pontos bájtjai maradnak meg. A nevét a blokkal együtt írjuk alá."])),
        ["editor.policyChange"] = new(
            new("Change the policy", ["A policy block replaces the policy from the next block on. It needs P signatures from the current policy."],
                ["Remove members to take them out. Add new members with new keys.", "Save every new key, by download or in this browser, before you sign the policy block.", "The new N, P and algorithms must still satisfy the majority rules and the chain rules."]),
            new("Richtlinie ändern", ["Ein Richtlinienblock ersetzt die Richtlinie ab dem nächsten Block. Er braucht P Signaturen der aktuellen Richtlinie."],
                ["Entfernen Sie Mitglieder, um sie zu streichen. Fügen Sie neue Mitglieder mit neuen Schlüsseln hinzu.", "Speichern Sie jeden neuen Schlüssel, durch Herunterladen oder in diesem Browser, bevor Sie den Richtlinienblock signieren.", "Die neuen Werte für N, P und Algorithmen müssen weiterhin die Mehrheitsregeln und die Kettenregeln erfüllen."]),
            new("Modificare la politica", ["Un blocco di politica sostituisce la politica a partire dal blocco successivo. Richiede P firme della politica attuale."],
                ["Rimuovi i membri per eliminarli. Aggiungi nuovi membri con nuove chiavi.", "Salva ogni nuova chiave, scaricandola o conservandola in questo browser, prima di firmare il blocco di politica.", "I nuovi valori di N, P e algoritmi devono comunque rispettare le regole di maggioranza e le regole della catena."]),
            new("Modifier la politique", ["Un bloc de politique remplace la politique à partir du bloc suivant. Il nécessite P signatures de la politique en vigueur."],
                ["Supprimez des membres pour les retirer. Ajoutez de nouveaux membres avec de nouvelles clés.", "Enregistrez chaque nouvelle clé, par téléchargement ou dans ce navigateur, avant de signer le bloc de politique.", "Les nouveaux N, P et algorithmes doivent toujours respecter les règles de majorité et les règles de la chaîne."]),
            new("Cambiar la política", ["Un bloque de política sustituye la política a partir del siguiente bloque. Necesita P firmas de la política vigente."],
                ["Quite miembros para eliminarlos. Añada miembros nuevos con claves nuevas.", "Guarde cada clave nueva, descargándola o guardándola en este navegador, antes de firmar el bloque de política.", "Los nuevos valores de N, P y algoritmos deben seguir cumpliendo las reglas de mayoría y las reglas de la cadena."]),
            new("Szabályzat módosítása", ["A szabályzatblokk a következő blokktól kezdve lecseréli a szabályzatot. A jelenlegi szabályzat P aláírását igényli."],
                ["A tagok eltávolításához jelölje meg őket. Új tagokat új kulcsokkal adhat hozzá.", "Mentse el minden új kulcsot, letöltéssel vagy ebben a böngészőben, mielőtt aláírja a szabályzatblokkot.", "Az új N, P és algoritmusoknak továbbra is meg kell felelniük a többségi szabályoknak és a lánc szabályainak."])),
    };

    /// <summary>Every topic id, for checks that each topic is complete in every language.</summary>
    public static IReadOnlyList<string> AllIds() => Documents.Keys.ToList();

    /// <summary>The help page topic for an app path, relative to the base address (for example "new" or "").</summary>
    public static string ForPath(string relativePath)
    {
        var end = relativePath.IndexOfAny(['?', '#']);
        var path = (end < 0 ? relativePath : relativePath[..end]).Trim('/');
        return path switch
        {
            New => New,
            Editor => Editor,
            Blockchain => Blockchain,
            _ => Start,
        };
    }

    /// <summary>The topic in <paramref name="language"/>. An unknown id gives the start topic.</summary>
    public static HelpDocument Get(string id, AppLanguage language) =>
        Documents.TryGetValue(id, out var document)
            ? document.Get(language)
            : Documents[Start].Get(language);

    /// <summary>All topics of the page the topic belongs to, in the order they are listed.</summary>
    public static IReadOnlyList<string> RelatedTo(string id)
    {
        var page = id.Split('.')[0];
        return Documents.Keys.Where(key => key.Split('.')[0] == page).ToList();
    }
}
