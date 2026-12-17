namespace SignChain.Web.Services;

/// <summary>One section of the blockchain introduction: a heading, its paragraphs and an optional bulleted list.</summary>
public sealed record ArticleSection(string Heading, string[] Paragraphs, string[] Points);

/// <summary>The blockchain introduction: a title, a lead sentence and its sections.</summary>
public sealed record ArticleText(string Title, string Lead, ArticleSection[] Sections);

/// <summary>
/// The blockchain introduction, in every supported language. Each language has the same number of sections, paragraphs
/// and points, so the page lays out the same way in every language.
/// </summary>
public static class BlockchainArticle
{
    private static readonly Localized<ArticleText> Text = new(
        // English
        new("Blockchain",
            "A blockchain is a shared record that grows by adding blocks. Each block is linked to the one before it by a cryptographic fingerprint, and the participants agree on each addition, so no single party owns the history.",
            [
                new("What a blockchain is",
                    [
                        "A blockchain is a list of records, called blocks. Each block holds data, such as a transaction or a document, together with a fingerprint of the block before it. Because every block depends on the one before, the blocks form a chain, and the order of the records is part of the record itself.",
                        "The idea is useful because many parties keep copies of the same chain and agree on what is added next. No single copy is authoritative, so no one can quietly rewrite the history that the others hold.",
                    ],
                    []),
                new("Hashes and links",
                    [
                        "A hash function such as SHA-256 turns any input, from one word to a large file, into a fixed-length value of 256 bits. The same input always gives the same value. A tiny change to the input gives an unrelated value, and finding two inputs with the same hash is computationally infeasible.",
                        "Each block stores the hash of its predecessor. If someone alters an old block, its hash changes, the next block no longer matches, and the break runs on to the newest block. Anyone who recomputes the links sees it. The chain is therefore tamper-evident: a change cannot pass unnoticed, although a party that controls enough of the copies could still rewrite them all.",
                    ],
                    []),
                new("Agreeing on the next block",
                    [
                        "A shared record needs a rule for who may add a block and when a block becomes final. Participants may not trust each other, may be offline, and may receive messages in different orders. This rule is called a consensus mechanism. The main approaches are:",
                    ],
                    [
                        "Proof of work, as in Bitcoin: the right to propose a block goes to whoever first solves a costly computational puzzle. The longest valid chain is the accepted one. Security comes from the energy spent.",
                        "Proof of stake, as in Ethereum since 2022: validators lock up cryptocurrency as a stake and are chosen to propose and vote. Dishonest behaviour can cost them the stake.",
                        "Signatures from permitted members, as in SignChain: the chain's policy names a known set of members. A block is accepted once enough of them sign it, and the policy itself can change only with signatures from the current members.",
                    ]),
                new("Keys and signatures",
                    [
                        "A digital signature shows that the holder of a private key approved a block. Anyone can verify it with the matching public key, but nobody can forge it without the private key. On a blockchain, a participant's identity is usually its public key, or a fingerprint of it.",
                        "The choice of algorithm matters over the long life of a record. Elliptic-curve signatures such as ECDSA P-256 are widely used but classical: a sufficiently large quantum computer could break them. SignChain's default algorithms, ML-DSA (FIPS 204) and SLH-DSA (FIPS 205), are designed to resist such attacks. Their keys and signatures are larger, which is the price of that protection.",
                    ],
                    []),
                new("Trusted time",
                    [
                        "A chain proves the order of its blocks, but not when they were written. A timestamp adds a claim about time: a time-stamping authority signs the block's hash together with the current time, following the RFC 3161 standard. SignChain attaches such a token to every block, the genesis block included.",
                        "A timestamp is only as trustworthy as its signer. The signature proves who issued the token, not that the signer's clock was right, and each reader must decide whether to trust that signer. SignChain's local fallback uses this machine's clock and a self-signed certificate, so no third party vouches for the time.",
                    ],
                    []),
                new("Replicas, forks and finality",
                    [
                        "Each participant keeps a replica of the chain and receives new blocks over a network. Messages arrive late or not at all, so replicas can briefly disagree, for example when two proposers publish different blocks for the same position. Such a split is a fork. The consensus rules decide which branch the network accepts.",
                        "A block is final when enough signers have approved it that a conflicting block cannot gather the same support. In SignChain, each honest member writes its choice to a journal before signing, so it never signs two blocks for the same index. A dishonest member could still sign twice, so the thresholds are chosen such that any two quorums overlap in more members than could misbehave.",
                    ],
                    []),
                new("Kinds of blockchain",
                    [
                        "Public blockchains, such as Bitcoin and Ethereum, let anyone join, read and write, and rely on consensus among strangers. Permissioned blockchains admit only known participants. They suit consortia, companies and institutions, because the members agree faster and set the access rules themselves. A private chain is run by one organisation and mainly provides a tamper-evident audit trail.",
                    ],
                    []),
                new("Uses, limits and SignChain",
                    [
                        "Blockchains suit records that several parties must trust but none should own: the provenance of goods, notarised documents, shared registers, approval trails and audit logs. Digital currency is the best-known use, but not the only one.",
                        "A blockchain shows what was recorded and in what order, not whether it is true. Wrong data written at the start stays wrong. A lost key cannot be recovered, and a stolen key signs as its owner. Everything in a chain is copied to every replica, so personal data needs care. Public chains can be slow and costly to use.",
                        "SignChain is a permissioned chain for signed records. Its policy, stored in the chain, lists the members, thresholds and allowed algorithms, and it changes only with signatures from the current members. The browser app checks a chain block by block when you open it, so you can verify a downloaded .signchain file without trusting this server.",
                    ],
                    []),
            ]),
        // German
        new("Blockchain",
            "Eine Blockchain ist ein gemeinsam geführtes Protokoll, das durch Anfügen von Blöcken wächst. Jeder Block ist über einen kryptografischen Fingerabdruck mit dem vorherigen verbunden, und die Teilnehmer einigen sich auf jede Ergänzung, sodass keine einzelne Partei die Historie besitzt.",
            [
                new("Was eine Blockchain ist",
                    [
                        "Eine Blockchain ist eine Liste von Einträgen, den Blöcken. Jeder Block enthält Daten, etwa eine Transaktion oder ein Dokument, zusammen mit einem Fingerabdruck des vorherigen Blocks. Da jeder Block vom vorherigen abhängt, bilden die Blöcke eine Kette, und die Reihenfolge der Einträge ist Teil des Eintrags selbst.",
                        "Nützlich ist die Idee, weil viele Parteien Kopien derselben Kette führen und sich darüber einigen, was als Nächstes hinzukommt. Keine Kopie ist maßgeblich, daher kann niemand unbemerkt die Historie umschreiben, die die anderen besitzen.",
                    ],
                    []),
                new("Hashes und Verkettung",
                    [
                        "Eine Hashfunktion wie SHA-256 macht aus jeder Eingabe, vom einzelnen Wort bis zur großen Datei, einen Wert fester Länge von 256 Bit. Dieselbe Eingabe ergibt immer denselben Wert. Eine winzige Änderung ergibt einen völlig anderen Wert, und zwei Eingaben mit gleichem Hash zu finden ist praktisch unmöglich.",
                        "Jeder Block speichert den Hash seines Vorgängers. Ändert jemand einen alten Block, ändert sich dessen Hash, der nächste Block passt nicht mehr, und der Bruch zieht sich bis zum neuesten Block. Wer die Verkettung nachrechnet, sieht ihn. Die Kette ist also manipulationsanzeigend: Eine Änderung fällt auf, auch wenn eine Partei, die genügend Kopien kontrolliert, sie alle neu schreiben könnte.",
                    ],
                    []),
                new("Über den nächsten Block entscheiden",
                    [
                        "Ein gemeinsam geführtes Protokoll braucht eine Regel dafür, wer einen Block anfügen darf und wann ein Block endgültig ist. Die Teilnehmer vertrauen einander vielleicht nicht, sind zeitweise offline und erhalten Nachrichten in unterschiedlicher Reihenfolge. Diese Regel heißt Konsensmechanismus. Die wichtigsten Ansätze sind:",
                    ],
                    [
                        "Proof of Work, wie bei Bitcoin: Das Recht, einen Block vorzuschlagen, erhält, wer zuerst ein aufwendiges Rechenproblem löst. Gültig ist die längste gültige Kette. Die Sicherheit kommt aus dem eingesetzten Energieaufwand.",
                        "Proof of Stake, wie bei Ethereum seit 2022: Validatoren hinterlegen Kryptowährung als Einsatz und werden zum Vorschlagen und Abstimmen ausgewählt. Unehrliches Verhalten kann sie den Einsatz kosten.",
                        "Signaturen zugelassener Mitglieder, wie bei SignChain: Die Richtlinie der Kette nennt eine bekannte Mitgliederschaft. Ein Block gilt, sobald genügend Mitglieder ihn signiert haben, und die Richtlinie selbst ändert sich nur mit Signaturen der aktuellen Mitglieder.",
                    ]),
                new("Schlüssel und Signaturen",
                    [
                        "Eine digitale Signatur zeigt, dass der Inhaber eines privaten Schlüssels einen Block gebilligt hat. Jeder kann sie mit dem passenden öffentlichen Schlüssel prüfen, aber niemand kann sie ohne den privaten Schlüssel fälschen. Die Identität eines Teilnehmers ist auf einer Blockchain meist sein öffentlicher Schlüssel oder dessen Fingerabdruck.",
                        "Die Wahl des Algorithmus zählt über die lange Lebensdauer einer Aufzeichnung. Elliptische-Kurven-Signaturen wie ECDSA P-256 sind weit verbreitet, aber klassisch: Ein ausreichend großer Quantencomputer könnte sie brechen. Die Standardalgorithmen von SignChain, ML-DSA (FIPS 204) und SLH-DSA (FIPS 205), sind darauf ausgelegt, solchen Angriffen zu widerstehen. Ihre Schlüssel und Signaturen sind größer, das ist der Preis dieses Schutzes.",
                    ],
                    []),
                new("Verlässliche Zeit",
                    [
                        "Eine Kette belegt die Reihenfolge ihrer Blöcke, nicht aber, wann sie geschrieben wurden. Ein Zeitstempel fügt eine Zeitangabe hinzu: Eine Zeitstempelstelle signiert den Hash des Blocks zusammen mit der aktuellen Uhrzeit, nach dem Standard RFC 3161. SignChain hängt jedem Block einen solchen Token an, auch dem Genesis-Block.",
                        "Ein Zeitstempel ist nur so verlässlich wie sein Aussteller. Die Signatur belegt, wer den Token ausgestellt hat, nicht dass dessen Uhr richtig ging, und jeder Leser muss entscheiden, ob er diesem Aussteller vertraut. Die lokale Ersatzlösung von SignChain nutzt die Uhr dieses Rechners und ein selbst signiertes Zertifikat, sodass kein Dritter für die Zeit bürgt.",
                    ],
                    []),
                new("Replikate, Gabelungen und Endgültigkeit",
                    [
                        "Jeder Teilnehmer hält eine Replik der Kette und erhält neue Blöcke über ein Netzwerk. Nachrichten kommen verspätet oder gar nicht an, daher können Replikate kurzzeitig voneinander abweichen, etwa wenn zwei Vorschlagende unterschiedliche Blöcke für dieselbe Position veröffentlichen. Eine solche Aufspaltung heißt Gabelung. Die Konsensregeln entscheiden, welcher Zweig das Netzwerk akzeptiert.",
                        "Ein Block ist endgültig, wenn so viele Mitglieder ihn gebilligt haben, dass kein widersprechender Block dieselbe Unterstützung erhalten kann. In SignChain schreibt jedes ehrliche Mitglied seine Entscheidung vor dem Signieren in ein Journal und signiert daher nie zwei Blöcke für denselben Index. Ein unehrliches Mitglied könnte trotzdem zweimal signieren. Die Schwellenwerte sind deshalb so gewählt, dass sich zwei Quoren in mehr Mitgliedern überschneiden, als sich unehrlich verhalten könnten.",
                    ],
                    []),
                new("Arten von Blockchains",
                    [
                        "Öffentliche Blockchains wie Bitcoin und Ethereum lassen jeden mitmachen, lesen und schreiben und stützen sich auf den Konsens unter Unbekannten. Genehmigte Blockchains lassen nur bekannte Teilnehmer zu. Sie eignen sich für Konsortien, Unternehmen und Institutionen, weil die Mitglieder schneller einig werden und die Zugriffsregeln selbst festlegen. Eine private Kette betreibt eine einzelne Organisation und bietet vor allem einen manipulationsanzeigenden Prüfpfad.",
                    ],
                    []),
                new("Einsatz, Grenzen und SignChain",
                    [
                        "Blockchains eignen sich für Aufzeichnungen, denen mehrere Parteien vertrauen müssen, die aber niemandem allein gehören sollten: Herkunftsnachweise für Waren, beglaubigte Dokumente, gemeinsame Register, Freigabeprotokolle und Prüfpfade. Digitales Geld ist die bekannteste Anwendung, aber nicht die einzige.",
                        "Eine Blockchain zeigt, was in welcher Reihenfolge aufgezeichnet wurde, nicht, ob es stimmt. Falsche Daten, die am Anfang geschrieben wurden, bleiben falsch. Ein verlorener Schlüssel lässt sich nicht wiederherstellen, und ein gestohlener Schlüssel signiert im Namen seines Besitzers. Alles in einer Kette wird auf jede Replik kopiert, personenbezogene Daten brauchen daher Sorgfalt. Öffentliche Ketten können langsam und in der Nutzung teuer sein.",
                        "SignChain ist eine genehmigte Kette für signierte Aufzeichnungen. Ihre Richtlinie, die in der Kette selbst gespeichert ist, nennt Mitglieder, Schwellenwerte und zulässige Algorithmen und ändert sich nur mit Signaturen der aktuellen Mitglieder. Die Browser-App prüft eine Kette beim Öffnen Block für Block, sodass Sie eine heruntergeladene .signchain-Datei prüfen können, ohne diesem Server zu vertrauen.",
                    ],
                    []),
            ]),
        // Italian
        new("Blockchain",
            "Una blockchain è un registro condiviso che cresce aggiungendo blocchi. Ogni blocco è collegato a quello precedente da un'impronta crittografica, e i partecipanti concordano su ogni aggiunta, quindi nessuna parte singola possiede la storia.",
            [
                new("Che cos'è una blockchain",
                    [
                        "Una blockchain è una lista di registrazioni, chiamate blocchi. Ogni blocco contiene dati, come una transazione o un documento, insieme all'impronta del blocco precedente. Poiché ogni blocco dipende da quello prima, i blocchi formano una catena, e l'ordine delle registrazioni fa parte della registrazione stessa.",
                        "L'idea è utile perché molte parti conservano copie della stessa catena e concordano su cosa si aggiunge dopo. Nessuna copia fa fede da sola, quindi nessuno può riscrivere in silenzio la storia che gli altri possiedono.",
                    ],
                    []),
                new("Hash e collegamenti",
                    [
                        "Una funzione di hash come SHA-256 trasforma qualsiasi input, da una sola parola a un file grande, in un valore di lunghezza fissa di 256 bit. Lo stesso input dà sempre lo stesso valore. Una piccola modifica produce un valore completamente diverso, e trovare due input con lo stesso hash è computazionalmente impraticabile.",
                        "Ogni blocco memorizza l'hash del predecessore. Se qualcuno altera un blocco vecchio, il suo hash cambia, il blocco successivo non corrisponde più e la frattura risale fino al blocco più recente. Chi ricalcola i collegamenti la vede. La catena è quindi a prova di manomissione: una modifica non passa inosservata, anche se una parte che controlla abbastanza copie potrebbe riscriverle tutte.",
                    ],
                    []),
                new("Concordare il blocco successivo",
                    [
                        "Un registro condiviso ha bisogno di una regola che stabilisca chi può aggiungere un blocco e quando un blocco diventa definitivo. I partecipanti possono non fidarsi l'uno dell'altro, possono essere offline e ricevere messaggi in ordine diverso. Questa regola si chiama meccanismo di consenso. I principali approcci sono:",
                    ],
                    [
                        "Proof of work, come in Bitcoin: il diritto di proporre un blocco va a chi risolve per primo un costoso problema computazionale. Viene accettata la catena valida più lunga. La sicurezza deriva dall'energia spesa.",
                        "Proof of stake, come in Ethereum dal 2022: i validatori vincolano criptovaluta come garanzia e vengono scelti per proporre e votare. Un comportamento scorretto può costare loro la garanzia.",
                        "Firme di membri autorizzati, come in SignChain: la politica della catena elenca un insieme noto di membri. Un blocco è accettato quando lo firma un numero sufficiente di loro, e la politica stessa può cambiare solo con le firme dei membri attuali.",
                    ]),
                new("Chiavi e firme",
                    [
                        "Una firma digitale dimostra che il titolare di una chiave privata ha approvato un blocco. Chiunque può verificarla con la chiave pubblica corrispondente, ma nessuno può falsificarla senza la chiave privata. Su una blockchain l'identità di un partecipante è di solito la sua chiave pubblica, o la sua impronta.",
                        "La scelta dell'algoritmo conta per la lunga durata di una registrazione. Le firme a curve ellittiche come ECDSA P-256 sono molto diffuse ma classiche: un computer quantistico sufficientemente grande potrebbe romperle. Gli algoritmi predefiniti di SignChain, ML-DSA (FIPS 204) e SLH-DSA (FIPS 205), sono progettati per resistere a questi attacchi. Le loro chiavi e firme sono più grandi, ed è il prezzo di questa protezione.",
                    ],
                    []),
                new("Un tempo affidabile",
                    [
                        "Una catena dimostra l'ordine dei suoi blocchi, ma non quando sono stati scritti. Una marca temporale aggiunge un'indicazione di tempo: un'autorità di marcatura temporale firma l'hash del blocco insieme all'ora corrente, secondo lo standard RFC 3161. SignChain allega un token di questo tipo a ogni blocco, compreso il blocco genesi.",
                        "Una marca temporale è affidabile quanto il suo firmatario. La firma dimostra chi ha emesso il token, non che l'orologio del firmatario fosse corretto, e chi legge deve decidere se fidarsi di quel firmatario. La soluzione di ripiego locale di SignChain usa l'orologio di questo computer e un certificato autofirmato, quindi nessuna terza parte garantisce l'orario.",
                    ],
                    []),
                new("Repliche, biforcazioni e finalità",
                    [
                        "Ogni partecipante conserva una replica della catena e riceve i nuovi blocchi attraverso una rete. I messaggi arrivano in ritardo o non arrivano affatto, quindi le repliche possono discordare per un breve periodo, per esempio quando due proponenti pubblicano blocchi diversi per la stessa posizione. Una divisione del genere si chiama biforcazione. Le regole di consenso decidono quale ramo la rete accetta.",
                        "Un blocco è definitivo quando abbastanza firmatari l'hanno approvato da impedire che un blocco in conflitto raccolga lo stesso sostegno. In SignChain ogni membro onesto registra la propria scelta in un giornale prima di firmare, quindi non firma mai due blocchi per lo stesso indice. Un membro disonesto potrebbe comunque firmare due volte, perciò le soglie sono scelte in modo che due quorum si sovrappongano in più membri di quanti possano comportarsi in modo scorretto.",
                    ],
                    []),
                new("Tipi di blockchain",
                    [
                        "Le blockchain pubbliche, come Bitcoin ed Ethereum, consentono a chiunque di partecipare, leggere e scrivere, e si basano sul consenso tra sconosciuti. Le blockchain autorizzate ammettono solo partecipanti noti. Sono adatte a consorzi, aziende e istituzioni, perché i membri raggiungono l'accordo più in fretta e stabiliscono loro stessi le regole di accesso. Una catena privata è gestita da una sola organizzazione e offre soprattutto una traccia di controllo a prova di manomissione.",
                    ],
                    []),
                new("Usi, limiti e SignChain",
                    [
                        "Le blockchain si adattano a registrazioni di cui più parti devono fidarsi ma che nessuna dovrebbe possedere da sola: la provenienza dei beni, documenti notarili, registri condivisi, tracce di approvazione e log di controllo. La valuta digitale è l'uso più noto, ma non l'unico.",
                        "Una blockchain mostra cosa è stato registrato e in quale ordine, non se è vero. I dati sbagliati scritti all'inizio restano sbagliati. Una chiave smarrita non si recupera, e una chiave rubata firma al posto del suo titolare. Tutto ciò che è in una catena viene copiato su ogni replica, quindi i dati personali richiedono cautela. Le catene pubbliche possono essere lente e costose da usare.",
                        "SignChain è una catena autorizzata per registrazioni firmate. La sua politica, memorizzata nella catena, elenca membri, soglie e algoritmi ammessi, e cambia solo con le firme dei membri attuali. L'app nel browser verifica una catena blocco per blocco all'apertura, così puoi controllare un file .signchain scaricato senza fidarti di questo server.",
                    ],
                    []),
            ]),
        // French
        new("Blockchain",
            "Une blockchain est un registre partagé qui s'allonge par l'ajout de blocs. Chaque bloc est relié au précédent par une empreinte cryptographique, et les participants s'accordent sur chaque ajout : aucune partie ne possède seule l'historique.",
            [
                new("Qu'est-ce qu'une blockchain",
                    [
                        "Une blockchain est une liste d'enregistrements appelés blocs. Chaque bloc contient des données, comme une transaction ou un document, ainsi que l'empreinte du bloc précédent. Comme chaque bloc dépend de celui qui le précède, les blocs forment une chaîne, et l'ordre des enregistrements fait partie de l'enregistrement lui-même.",
                        "L'idée est utile parce que de nombreuses parties conservent des copies de la même chaîne et s'accordent sur ce qui est ajouté ensuite. Aucune copie ne fait autorité à elle seule : personne ne peut réécrire discrètement l'historique que les autres détiennent.",
                    ],
                    []),
                new("Empreintes et chaînage",
                    [
                        "Une fonction de hachage comme SHA-256 transforme n'importe quelle entrée, d'un mot à un gros fichier, en une valeur de longueur fixe de 256 bits. La même entrée donne toujours la même valeur. Une modification infime produit une valeur sans rapport, et trouver deux entrées ayant le même haché est pratiquement impossible.",
                        "Chaque bloc enregistre le haché de son prédécesseur. Si quelqu'un modifie un ancien bloc, son haché change, le bloc suivant ne correspond plus, et la rupture remonte jusqu'au bloc le plus récent. Quiconque recalcule les liens la voit. La chaîne est donc à détection de falsification : une modification ne passe pas inaperçue, même si une partie qui contrôle assez de copies pourrait toutes les réécrire.",
                    ],
                    []),
                new("S'accorder sur le bloc suivant",
                    [
                        "Un registre partagé a besoin d'une règle qui précise qui peut ajouter un bloc et quand un bloc devient définitif. Les participants peuvent ne pas se faire confiance, être hors ligne ou recevoir les messages dans un autre ordre. Cette règle s'appelle un mécanisme de consensus. Les principales approches sont :",
                    ],
                    [
                        "La preuve de travail, comme dans Bitcoin : le droit de proposer un bloc revient à celui qui résout le premier un coûteux problème de calcul. La chaîne valide la plus longue fait référence. La sécurité vient de l'énergie dépensée.",
                        "La preuve d'enjeu, comme dans Ethereum depuis 2022 : des validateurs bloquent de la cryptomonnaie en garantie et sont choisis pour proposer et voter. Un comportement malhonnête peut leur coûter cette garantie.",
                        "Les signatures de membres autorisés, comme dans SignChain : la politique de la chaîne nomme un ensemble connu de membres. Un bloc est accepté lorsque suffisamment d'entre eux l'ont signé, et la politique ne change qu'avec les signatures des membres en fonction.",
                    ]),
                new("Clés et signatures",
                    [
                        "Une signature numérique prouve que le détenteur d'une clé privée a approuvé un bloc. Chacun peut la vérifier avec la clé publique correspondante, mais personne ne peut la falsifier sans la clé privée. Sur une blockchain, l'identité d'un participant est en général sa clé publique, ou son empreinte.",
                        "Le choix de l'algorithme compte pour la longue durée de vie d'un enregistrement. Les signatures sur courbes elliptiques, comme ECDSA P-256, sont très répandues mais classiques : un ordinateur quantique suffisamment puissant pourrait les casser. Les algorithmes par défaut de SignChain, ML-DSA (FIPS 204) et SLH-DSA (FIPS 205), sont conçus pour résister à ces attaques. Leurs clés et signatures sont plus volumineuses : c'est le prix de cette protection.",
                    ],
                    []),
                new("Un temps digne de confiance",
                    [
                        "Une chaîne prouve l'ordre de ses blocs, pas le moment où ils ont été écrits. Un horodatage ajoute une indication de temps : une autorité d'horodatage signe le haché du bloc avec l'heure courante, selon la norme RFC 3161. SignChain joint un jeton de ce type à chaque bloc, y compris le bloc genèse.",
                        "Un horodatage n'est aussi fiable que son signataire. La signature prouve qui a émis le jeton, pas que l'horloge du signataire était juste, et chaque lecteur doit décider s'il fait confiance à ce signataire. La solution de repli locale de SignChain utilise l'horloge de cette machine et un certificat auto-signé : aucun tiers ne garantit l'heure.",
                    ],
                    []),
                new("Répliques, bifurcations et finalité",
                    [
                        "Chaque participant détient une réplique de la chaîne et reçoit les nouveaux blocs par le réseau. Les messages arrivent en retard ou pas du tout, si bien que les répliques peuvent diverger brièvement, par exemple lorsque deux proposants publient des blocs différents pour la même position. Une telle scission est une bifurcation. Les règles de consensus décident de la branche que le réseau accepte.",
                        "Un bloc est définitif lorsque assez de signataires l'ont approuvé pour qu'un bloc contradictoire ne puisse pas réunir le même soutien. Dans SignChain, chaque membre honnête inscrit son choix dans un journal avant de signer, et ne signe donc jamais deux blocs pour le même index. Un membre malhonnête peut tout de même signer deux fois : les seuils sont donc choisis pour que deux quorums se recouvrent sur plus de membres qu'il n'en existe de susceptibles de se comporter mal.",
                    ],
                    []),
                new("Types de blockchains",
                    [
                        "Les blockchains publiques, comme Bitcoin et Ethereum, permettent à chacun de participer, de lire et d'écrire, et reposent sur un consensus entre inconnus. Les blockchains à participants autorisés n'admettent que des participants connus. Elles conviennent aux consortiums, aux entreprises et aux institutions, car les membres s'accordent plus vite et fixent eux-mêmes les règles d'accès. Une chaîne privée est gérée par une seule organisation et offre surtout une piste d'audit à détection de falsification.",
                    ],
                    []),
                new("Usages, limites et SignChain",
                    [
                        "Les blockchains conviennent aux enregistrements auxquels plusieurs parties doivent se fier sans qu'aucune ne doive les posséder : provenance de marchandises, documents notariés, registres partagés, circuits d'approbation et journaux d'audit. La monnaie numérique est l'usage le plus connu, mais pas le seul.",
                        "Une blockchain montre ce qui a été enregistré et dans quel ordre, pas si c'est vrai. Des données fausses écrites au départ restent fausses. Une clé perdue ne se récupère pas, et une clé volée signe au nom de son propriétaire. Tout ce qui figure dans une chaîne est copié sur chaque réplique : les données personnelles demandent donc du soin. Les chaînes publiques peuvent être lentes et coûteuses à utiliser.",
                        "SignChain est une chaîne à participants autorisés pour des enregistrements signés. Sa politique, stockée dans la chaîne, liste les membres, les seuils et les algorithmes admis, et ne change qu'avec les signatures des membres en fonction. L'application dans le navigateur vérifie une chaîne bloc par bloc à l'ouverture : vous pouvez contrôler un fichier .signchain téléchargé sans faire confiance à ce serveur.",
                    ],
                    []),
            ]),
        // Spanish
        new("Blockchain",
            "Una blockchain es un registro compartido que crece añadiendo bloques. Cada bloque está unido al anterior mediante una huella criptográfica, y los participantes acuerdan cada adición, de modo que ninguna parte por sí sola posee la historia.",
            [
                new("Qué es una blockchain",
                    [
                        "Una blockchain es una lista de registros llamados bloques. Cada bloque contiene datos, como una transacción o un documento, junto con la huella del bloque anterior. Como cada bloque depende del que lo precede, los bloques forman una cadena, y el orden de los registros forma parte del propio registro.",
                        "La idea resulta útil porque muchas partes conservan copias de la misma cadena y acuerdan qué se añade después. Ninguna copia es autoritativa por sí sola, así que nadie puede reescribir en silencio la historia que tienen los demás.",
                    ],
                    []),
                new("Huellas y enlaces",
                    [
                        "Una función hash como SHA-256 convierte cualquier entrada, desde una palabra hasta un archivo grande, en un valor de longitud fija de 256 bits. La misma entrada siempre da el mismo valor. Un cambio mínimo produce un valor completamente distinto, y encontrar dos entradas con el mismo hash es computacionalmente inviable.",
                        "Cada bloque guarda el hash de su predecesor. Si alguien altera un bloque antiguo, su hash cambia, el bloque siguiente deja de coincidir y la ruptura llega hasta el bloque más reciente. Quien recalcule los enlaces lo verá. Por eso la cadena es a prueba de manipulación: un cambio no pasa desapercibido, aunque una parte que controle suficientes copias podría reescribirlas todas.",
                    ],
                    []),
                new("Acordar el siguiente bloque",
                    [
                        "Un registro compartido necesita una regla que determine quién puede añadir un bloque y cuándo un bloque es definitivo. Los participantes pueden no confiar unos en otros, estar desconectados o recibir mensajes en distinto orden. Esa regla se llama mecanismo de consenso. Los principales enfoques son:",
                    ],
                    [
                        "Prueba de trabajo, como en Bitcoin: el derecho a proponer un bloque lo obtiene quien resuelve antes un costoso problema computacional. Se acepta la cadena válida más larga. La seguridad procede de la energía gastada.",
                        "Prueba de participación, como en Ethereum desde 2022: los validadores bloquean criptomoneda como garantía y son elegidos para proponer y votar. Un comportamiento deshonesto puede costarles esa garantía.",
                        "Firmas de miembros autorizados, como en SignChain: la política de la cadena nombra un conjunto conocido de miembros. Un bloque se acepta cuando suficientes de ellos lo firman, y la propia política solo puede cambiar con firmas de los miembros actuales.",
                    ]),
                new("Claves y firmas",
                    [
                        "Una firma digital demuestra que el titular de una clave privada aprobó un bloque. Cualquiera puede verificarla con la clave pública correspondiente, pero nadie puede falsificarla sin la clave privada. En una blockchain, la identidad de un participante suele ser su clave pública, o una huella de ella.",
                        "La elección del algoritmo importa a lo largo de la vida de un registro. Las firmas de curva elíptica, como ECDSA P-256, están muy extendidas pero son clásicas: un ordenador cuántico suficientemente grande podría romperlas. Los algoritmos predeterminados de SignChain, ML-DSA (FIPS 204) y SLH-DSA (FIPS 205), están diseñados para resistir esos ataques. Sus claves y firmas son más grandes, y ese es el precio de la protección.",
                    ],
                    []),
                new("Un tiempo fiable",
                    [
                        "Una cadena demuestra el orden de sus bloques, pero no cuándo se escribieron. Una marca de tiempo añade una afirmación sobre la hora: una autoridad de sellado de tiempo firma el hash del bloque junto con la hora actual, según el estándar RFC 3161. SignChain adjunta un token de este tipo a cada bloque, incluido el bloque génesis.",
                        "Una marca de tiempo es tan fiable como quien la firma. La firma demuestra quién emitió el token, no que el reloj del emisor fuera correcto, y cada lector debe decidir si confía en ese emisor. La alternativa local de SignChain usa el reloj de este equipo y un certificado autofirmado, así que ningún tercero avala la hora.",
                    ],
                    []),
                new("Réplicas, bifurcaciones y finalidad",
                    [
                        "Cada participante mantiene una réplica de la cadena y recibe los bloques nuevos por una red. Los mensajes llegan con retraso o no llegan, así que las réplicas pueden discrepar brevemente, por ejemplo cuando dos proponentes publican bloques distintos para la misma posición. Esa división se llama bifurcación. Las reglas de consenso deciden qué rama acepta la red.",
                        "Un bloque es definitivo cuando lo han aprobado suficientes firmantes para que un bloque en conflicto no pueda reunir el mismo apoyo. En SignChain, cada miembro honesto anota su decisión en un diario antes de firmar, así que nunca firma dos bloques para el mismo índice. Un miembro deshonesto aún podría firmar dos veces, por eso los umbrales se eligen de modo que dos quórums se solapen en más miembros de los que podrían comportarse mal.",
                    ],
                    []),
                new("Tipos de blockchain",
                    [
                        "Las blockchains públicas, como Bitcoin y Ethereum, permiten que cualquiera participe, lea y escriba, y se apoyan en el consenso entre desconocidos. Las blockchains de participantes autorizados admiten solo a participantes conocidos. Son adecuadas para consorcios, empresas e instituciones, porque los miembros llegan antes a un acuerdo y ellos mismos fijan las reglas de acceso. Una cadena privada la gestiona una sola organización y ofrece sobre todo un registro de auditoría a prueba de manipulación.",
                    ],
                    []),
                new("Usos, límites y SignChain",
                    [
                        "Las blockchains encajan con registros en los que deben confiar varias partes pero que ninguna debería poseer: el origen de bienes, documentos notariados, registros compartidos, trazas de aprobación y registros de auditoría. La moneda digital es el uso más conocido, pero no el único.",
                        "Una blockchain muestra qué se registró y en qué orden, no si es verdad. Los datos erróneos escritos al principio siguen siendo erróneos. Una clave perdida no se puede recuperar, y una clave robada firma como su propietario. Todo lo que hay en una cadena se copia a cada réplica, así que los datos personales requieren cuidado. Las cadenas públicas pueden ser lentas y costosas de usar.",
                        "SignChain es una cadena de participantes autorizados para registros firmados. Su política, guardada en la cadena, enumera los miembros, los umbrales y los algoritmos permitidos, y solo cambia con firmas de los miembros actuales. La aplicación del navegador verifica una cadena bloque a bloque al abrirla, así que puede comprobar un archivo .signchain descargado sin confiar en este servidor.",
                    ],
                    []),
            ]),
        // Hungarian
        new("Blokklánc",
            "A blokklánc közösen vezetett nyilvántartás, amely blokkok hozzáadásával bővül. Minden blokk kriptográfiai ujjlenyomattal kapcsolódik az előzőhöz, és a résztvevők minden bővítésről megegyeznek, így a történetet nem egyetlen fél birtokolja.",
            [
                new("Mi az a blokklánc",
                    [
                        "A blokklánc blokknak nevezett bejegyzések listája. Minden blokk tartalmaz adatot, például tranzakciót vagy dokumentumot, valamint az előző blokk ujjlenyomatát. Mivel minden blokk az előzőtől függ, a blokkok láncot alkotnak, és a bejegyzések sorrendje maga is része a bejegyzésnek.",
                        "Az ötlet azért hasznos, mert sok fél ugyanannak a láncnak a másolatait őrzi, és megegyezik abban, mi kerül be legközelebb. Egyetlen másolat sem mérvadó önmagában, így senki sem írhatja át csendben azt a történetet, amelyet a többiek is birtokolnak.",
                    ],
                    []),
                new("Ujjlenyomatok és láncolás",
                    [
                        "Az SHA-256 hashfüggvény bármilyen bemenetet, az egyetlen szótól a nagy fájlig, 256 bites, rögzített hosszúságú értékké alakít. Ugyanaz a bemenet mindig ugyanazt az értéket adja. Egy apró változtatás teljesen más értéket eredményez, és két, azonos hasht adó bemenet megtalálása gyakorlatilag lehetetlen.",
                        "Minden blokk tárolja az elődje hashét. Ha valaki megváltoztat egy régi blokkot, annak hashe megváltozik, a következő blokk már nem illeszkedik, és a törés a legfrissebb blokkig végigfut. Aki újraszámolja a kapcsolatokat, ezt látja. A lánc tehát manipulációjelző: a változtatás nem marad észrevétlen, bár aki elég másolatot irányít, mindet átírhatja.",
                    ],
                    []),
                new("Megegyezés a következő blokkról",
                    [
                        "A közös nyilvántartáshoz szabály kell arra, hogy ki adhat hozzá blokkot, és mikor válik a blokk véglegessé. A résztvevők nem feltétlenül bíznak egymásban, lehetnek offline állapotban, és az üzeneteket eltérő sorrendben kaphatják meg. Ezt a szabályt konszenzusi mechanizmusnak nevezzük. A főbb megközelítések:",
                    ],
                    [
                        "Munkabizonyíték (proof of work), mint a Bitcoinban: a blokk javaslására jogot az kap, aki elsőként old meg egy költséges számítási feladatot. Az elfogadott a leghosszabb érvényes lánc. A biztonságot az elköltött energia adja.",
                        "Letéti bizonyíték (proof of stake), mint az Ethereumban 2022 óta: a validátorok kriptovalutát zárolnak letétként, és javaslattevésre, szavazásra választják őket. A tisztességtelen viselkedés elveszítheti velük a letétet.",
                        "A jóváhagyott tagok aláírásai, mint a SignChainben: a lánc szabályzata egy ismert tagi kört nevez meg. Egy blokk akkor fogadott el, ha elegen aláírják, és maga a szabályzat csak a jelenlegi tagok aláírásával módosítható.",
                    ]),
                new("Kulcsok és aláírások",
                    [
                        "A digitális aláírás bizonyítja, hogy a privát kulcs birtokosa jóváhagyta a blokkot. Bárki ellenőrizheti a hozzá tartozó nyilvános kulccsal, de a privát kulcs nélkül senki sem hamisíthatja meg. Blokkláncon a résztvevő azonosítója általában a nyilvános kulcsa, vagy annak ujjlenyomata.",
                        "Az algoritmus megválasztása a bejegyzés hosszú élettartama miatt fontos. Az ECDSA P-256 típusú elliptikus görbés aláírások széles körben elterjedtek, de klasszikusak: elég nagy kvantumszámítógép törhetné fel őket. A SignChain alapértelmezett algoritmusai, az ML-DSA (FIPS 204) és az SLH-DSA (FIPS 205), ilyen támadások ellen készültek. Kulcsaik és aláírásaik nagyobbak, ez a védelem ára.",
                    ],
                    []),
                new("Megbízható idő",
                    [
                        "A lánc a blokkok sorrendjét bizonyítja, de nem azt, hogy mikor íródtak. Az időbélyeg időre vonatkozó állítást fűz hozzá: egy időbélyeg-hitelesítő hatóság a blokk hashét a pillanatnyi idővel együtt írja alá, az RFC 3161 szabvány szerint. A SignChain minden blokkhoz csatol ilyen tokent, a genezisblokkot is beleértve.",
                        "Az időbélyeg annyira megbízható, mint az aláírója. Az aláírás azt igazolja, ki bocsátotta ki a tokent, nem azt, hogy az aláíró órája pontos volt-e, és minden olvasónak magának kell eldöntenie, megbízik-e ebben az aláíróban. A SignChain helyi tartalék megoldása ennek a gépnek az óráját és egy saját aláírású tanúsítványt használ, így harmadik fél sem garantálja az időt.",
                    ],
                    []),
                new("Replikák, elágazások és véglegesség",
                    [
                        "Minden résztvevő tartja a lánc egy replikáját, és hálózaton keresztül kapja az új blokkokat. Az üzenetek késve érkeznek, vagy egyáltalán nem, ezért a replikák rövid ideig eltérhetnek egymástól, például ha két javaslattevő más blokkot tesz közzé ugyanarra a helyre. Az ilyen szétválás az elágazás. A konszenzusi szabályok döntik el, melyik ágat fogadja el a hálózat.",
                        "Egy blokk akkor válik véglegessé, ha elég aláíró hagyta jóvá ahhoz, hogy egy ellentmondó blokk ugyanekkora támogatást ne gyűjthessen. A SignChainben minden becsületes tag az aláírás előtt naplózza a döntését, így soha nem ír alá két blokkot ugyanarra az indexre. Egy tisztességtelen tag ezt mégis megteheti, ezért a küszöbértékeket úgy választják, hogy bármely két kvórum több tagban fedje egymást, mint ahány tag rosszul viselkedhet.",
                    ],
                    []),
                new("A blokkláncok típusai",
                    [
                        "A nyilvános blokkláncok, mint a Bitcoin és az Ethereum, bárkinek lehetővé teszik a csatlakozást, olvasást és írást, és idegenek közötti konszenzusra épülnek. A jóváhagyott résztvevős blokkláncok csak ismert résztvevőket engednek be. Konzorciumoknak, vállalatoknak és intézményeknek valók, mert a tagok gyorsabban megegyeznek, és a hozzáférési szabályokat maguk határozzák meg. A privát láncot egyetlen szervezet üzemelteti, és elsősorban manipulációjelző ellenőrzési naplót ad.",
                    ],
                    []),
                new("Felhasználás, korlátok és a SignChain",
                    [
                        "A blokkláncok olyan nyilvántartásokhoz illenek, amelyekben több félnek kell megbíznia, de egyiknek sem szabad birtokolnia: áruk eredetigazolása, hitelesített dokumentumok, közös nyilvántartások, jóváhagyási nyomvonalak és ellenőrzési naplók. A digitális pénz a legismertebb felhasználás, de nem az egyetlen.",
                        "A blokklánc azt mutatja meg, mit és milyen sorrendben rögzítettek, nem azt, hogy igaz-e. Az elején rögzített hibás adat hibás marad. Az elveszett kulcs nem állítható helyre, az ellopott kulccsal pedig a tulajdonos nevében írnak alá. A láncban lévő minden adat minden replikára másolódik, ezért a személyes adatokkal óvatosnak kell lenni. A nyilvános láncok lassúak és drágák lehetnek.",
                        "A SignChain jóváhagyott résztvevős lánc aláírt bejegyzésekhez. Szabályzata, amely a láncban tárolódik, felsorolja a tagokat, a küszöbértékeket és a megengedett algoritmusokat, és csak a jelenlegi tagok aláírásával módosítható. A böngészőalkalmazás megnyitáskor blokkonként ellenőrzi a láncot, így a letöltött .signchain fájlt anélkül ellenőrizheti, hogy ebben a szerverben kellene megbíznia.",
                    ],
                    []),
            ]));

    /// <summary>The introduction in <paramref name="language"/>.</summary>
    public static ArticleText Get(AppLanguage language) => Text.Get(language);
}
