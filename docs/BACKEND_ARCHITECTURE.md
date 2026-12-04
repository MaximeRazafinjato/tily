# Architecture backend (hôte C#)

L'hôte est une application C# .NET 10 avec une fenêtre WinUI 3 principale, plus une par fenêtre détachée dans le même processus (Windows App SDK, non empaquetée). Une WebView2 par fenêtre porte toute l'interface ; chaque pane navigateur a la sienne, et une popup de connexion dimensionnée (MSAL par exemple) s'ouvre dans une fenêtre WebView2 à part (spec, §14). L'hôte ne porte aucune interface métier : il gère la fenêtre, les terminaux, la persistance et les services locaux. L'interface entière est dans `web/`.

Chaque section donne le rôle d'un dossier, ses invariants et ses choix non évidents. Signatures, constantes, bornes et champs se lisent dans le code.

## Projets

| Projet | Rôle |
| --- | --- |
| `src/Tily.Core` | Bibliothèque testable sans interface, un dossier par domaine. Aucune dépendance WinUI. Dépendances externes : `Microsoft.Data.SqlClient` (réplication d'une base SQL Server de worktree) et `System.Security.Cryptography.Pkcs`, épinglée pour corriger une faille de la version qu'apporte SqlClient. |
| `src/Tily.Host` | `Tily.exe` (assembly `Tily`) : fenêtre WinUI 3, WebView2, pont hôte / web. Le moins de logique possible. |
| `src/Tily.Mcp` | `tily-mcp.exe` : serveur MCP stdio (`ModelContextProtocol.Core`) que Claude Code lance dans un pane. Il vérifie les arguments de chaque outil puis le relaie à son instance de Tily par le pipe de `Tily.Core/Mcp` ; une capture revient à Claude en image PNG. Hors de Tily (sans `TILY_PANE_ID`), il ne déclare ni outil ni instruction : rien n'entre dans le contexte de Claude. Il s'arrête quand Claude Code ferme son entrée standard. Compatible Native AOT : arguments construits en `JsonObject` et JSON par contextes source-générés (`TilyJsonContext`, `McpPipeJsonContext`), sans réflexion ; une collecte agressive suit la création des outils pour rendre leur mémoire de construction. Publié à côté de `Tily.exe` en exécutable natif (Native AOT), sans runtime .NET, il lit sa version sur le `Tily.dll` voisin ; en Debug, l'hôte copie sa version .NET. |
| `tests/Tily.Core.Tests` | Tests xUnit de `Tily.Core` (voir `docs/TESTING.md`). |

`Directory.Build.props` fixe `Nullable`, `ImplicitUsings`, x64, `win-x64` et la constante `TILY_BETA` quand `Channel=beta`.

## Tily.Core

Règles communes : tout fichier écrit passe par `AtomicFile` ; un fichier de réglages absent reçoit un gabarit, un champ absent prend sa valeur par défaut, un JSON illisible donne les défauts sans être réécrit ; toute erreur destinée à l'utilisateur est en français.

### Native/

Déclarations P/Invoke seules, sans logique : ConPTY, processus, Job Objects, fenêtre, shell Windows, Restart Manager. Tily utilise uniquement la ConPTY de Windows.

### Terminal/

Une pseudo-console par pane : `TerminalSession` assemble ConPTY, processus et Job Object autour d'un thread de lecture ; `TerminalManager` tient une session par pane.

- Le shell est créé suspendu, rattaché à un Job Object `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`, puis repris : aucun descendant n'y échappe, et fermer le pane termine tout l'arbre, enfants détachés compris.
- `STARTF_USESTDHANDLES` avec des handles vides : le shell n'hérite pas des entrées / sorties de Tily.
- `SetConsoleCtrlHandler(NULL, FALSE)` juste avant `CreateProcessW` : un Tily lancé par un script qui ignore Ctrl + C transmettrait sinon cet état au shell et à ses programmes.
- La commande initiale est écrite au premier OSC 7 pour PowerShell (prompt prêt), aussitôt pour les autres shells ; elle n'est jamais persistée.
- `Activity` (confirmation de fermeture), `Probes` (noms et PID des processus du Job Object, pour les agents) et `MissingDirectories` (dossiers courants disparus) interrogent les sessions vivantes. Les noms viennent d'un seul instantané Toolhelp par appel (`ProcessNames`), jamais de `Process.GetProcessById(…).ProcessName`, qui relit la liste de tous les processus du système à chaque PID.
- `UpdateEnvironment` fixe les variables ajoutées aux shells lancés ensuite : `BuildServerEnvironment` (réglage `transientBuildServers` de `persistence.json`) désactive la réutilisation des nœuds MSBuild, le serveur MSBuild et le serveur du compilateur C#.

### Shell/

Profils de shells (`ShellCatalog` : PowerShell 5.1 par défaut, PowerShell 7, CMD, Git Bash ; chemins dans `shells.json`), intégration PowerShell, lecture du dossier courant (`OscCwdParser`) et chemins déposés.

- Shell introuvable : erreur qui cite le chemin et le fichier de configuration, jamais de repli silencieux vers un autre shell.
- L'intégration PowerShell est un wrapper de prompt passé par `-EncodedCommand`, sans toucher au profil. Il émet OSC 7 (dans le système de fichiers seulement) et `OSC 6973` (`exec`, `done` avec durée et succès, `prompt` avec la hauteur de l'invite), lus par xterm.js. Il lit `$?` en premier et le rétablit par un `Write-Error` ignoré avant le prompt d'origine, comme VS Code, et reste compatible avec `Set-StrictMode`. Seuls PowerShell 5.1 et 7 rapportent leur dossier courant.
- `DroppedPaths` protège un chemin selon le shell ; pour PowerShell, entre guillemets simples, les apostrophes typographiques sont doublées comme les droites, car PowerShell les traite comme des apostrophes. Un chemin sans blanc (espaces insécables comprises) ni caractère spécial reste nu.

### Session/

Modèle de session (workspaces et leurs groupes, onglets, splits, panes terminal ou navigateur, onglets fermés, notes, favoris), sa validation et sa persistance (`SessionRepository`, `session.json`), texte des terminaux (`PaneTextRepository`), écriture atomique.

- `AtomicFile` écrit un `.tmp`, le force sur le disque (`Flush(true)`) puis le renomme : une coupure de courant ne laisse jamais un fichier vide.
- `SessionValidator` refuse une session incohérente (identifiants actifs, splits, ratios, profondeur, note trop longue, tâche d'un workspace sans identifiant, sans titre ou trop longue, groupe en double ou dont les workspaces ne se suivent pas) mais ramène à une valeur sûre ce qui ne mérite pas de perdre la session : valeur inconnue, largeur, liste trop longue, adresse invalide, workspace d'un groupe inconnu (sorti du groupe), groupe sans workspace (retiré).
- `session.json` est copié en `session.previous.json` avant chaque écriture. Un fichier illisible ou invalide est mis en quarantaine (`nom.corrompu-<horodatage>.ext`) et signalé, jamais écrasé en silence ; l'avant-dernier enregistrement est restauré s'il est valide, sinon la session initiale.
- Le texte des terminaux est à part de la disposition : un fichier par pane dans `text`, écrit atomiquement. `Save` n'écrit que les panes reçus, supprime ceux absents de la liste à garder et ignore un pane qui ferait dépasser la limite globale. Les formats antérieurs sont convertis à la lecture ; la version de session reste 2 pour qu'une version antérieure de Tily relise encore la disposition.

### Settings/

`SettingsService` agrège neuf fichiers de réglages : `shells.json`, `editor.json`, `persistence.json`, `projects.json`, `notifications.json`, `git.json`, `updates.json`, `appearance.json`, `shortcuts.json`. S'y ajoute `worktree-projects.json` (dépôt et dossier des worktrees par projet), hors export. Chaque fichier a son dépôt dans le dossier de son domaine.

- Les fichiers restent éditables à la main : l'écran Paramètres n'est qu'une autre façon de les écrire.
- `Save` valide tout (shell inconnu, éditeur vide, chemins relatifs, base des worktrees, raccourcis) avant d'écrire quoi que ce soit. `SaveAppearance` n'écrit que `appearance.json`.
- `Snapshot` rend les shells, les chemins des fichiers et des avertissements non bloquants : shell, éditeur (`CommandLocator` : chemin, `PATH` avec `PATHEXT`, App Paths), son `.wav`, dossiers des projets ou des worktrees introuvables.
- Import : version 1 ; `shells`, `editor`, `persistence` et `projectsRoot` obligatoires, autres clés (`shortcuts` comprise) facultatives. `Import` valide sans rien écrire et signale chaque valeur de persistance ramenée dans sa plage. L'export ne contient jamais la session, le texte ni les dossiers par projet.

### Appearance/

Couleurs de l'interface (spec, §3, « Couleurs »).

- `AccentTheme` calcule en OKLCH, à partir d'une seule couleur d'accent, les tokens `tily-*` teintés (luminosité fixe, saturation proportionnelle à celle de l'accent), le thème xterm.js et les couleurs de la barre de titre ; l'accent est borné en luminosité et en saturation, une couleur hors gamut sRGB perd de la saturation sans changer de teinte. Les couleurs d'état, de diff, de voies Git et de syntaxe restent dans `index.css`.
- `AmbianceSettingsModel` porte l'ambiance (fond, voile de l'interface, accent animé, terminaux, alertes d'agents, performance, presets de l'utilisateur) dans `appearance.json` ; `Normalized` borne chaque valeur, garde les couleurs valides (au moins deux par dégradé), ramène un type ou un effet inconnu à sa valeur par défaut (un type de fond absent de l'enum, lu par `LenientStringEnumConverter`, n'invalide pas le fichier) et écarte les presets sans nom, en double ou au nom d'un preset intégré (`AmbiancePresets`, envoyés avec les préréglages d'accent). Le web n'a ainsi rien à revalider. Les effets de fin d'hiver (`pluie-cadeaux`, `traineau`, `papier-cadeau`, `ho-ho-ho`) sont refusés pour l'attente et ceux d'attente (`clochettes`, `rafale-flocons`) pour la fin. `AmbianceSeasonModel` porte l'interrupteur de Noël (`Enabled`, activé par défaut), l'intensité de la neige sur l'interface (`off`, `very-light`, `flakes`, `normal`) les grelots (`JingleSound`, désactivés par défaut), la guirlande (`Garland`) et les compagnons d'hiver (`WinterCompanions`), activés par défaut.
- `CompanionOutfitModel` porte la tenue d'un compagnon (chapeau, visage, apparence, traînée, animation) ; `Normalized` efface tout identifiant inconnu. Les identifiants connus comprennent ceux des événements (`EventCosmeticCatalog`). `AppearanceSettingsModel.ProjectOutfits` range les tenues par projet, ou par dossier hors projet ; une tenue vide est retirée. `AccentResolver.ProjectsOf` joint sa tenue à chaque dossier.
- `AmbianceMedia` copie l'image ou la vidéo choisie dans `<données>/ambiance/` (types d'image et `.mp4`, `.webm` seulement), servie par le nom d'hôte virtuel `tily.ambiance` de la WebView2 de l'interface, qui gère les requêtes partielles d'une vidéo ; chaque enregistrement des réglages efface les autres fichiers du dossier. `MediaPath` n'est qu'un nom de fichier.
- `AccentResolver` construit le thème de la couleur de Tily, sinon du défaut du canal (`AccentPresets`), et donne le projet et la couleur de projet de chaque dossier (`ProjectsOf`), qui ne surligne qu'un nom. Le projet d'un dossier se lit sans lancer `git` (`GitContext.MainRepositoryRoot`) : dépôt principal d'un worktree, puis dossier de premier niveau de la racine des projets qui le contient (`SettingsModel.ProjectsRoots` : racine principale et autres dossiers des projets, la plus profonde l'emporte), sinon racine du dépôt hors de ces racines.

### Context/

Contexte Git d'un dossier (`GitContext`, qui donne aussi le dépôt principal d'un worktree) et actions locales (`LocalActions`) : Explorateur, éditeur (`editor.json`), liens.

- `GitContext` lit `.git`, `gitdir:` et `HEAD` sans lancer `git` : appelé à chaque `context.query` et pour chaque pane de `tily_layout`, il doit rester instantané.
- La sélection dans l'Explorateur passe par `SHOpenFolderAndSelectItems`, sans ligne de commande : virgules et espaces ne gênent pas, contrairement à `explorer /select,`.
- L'éditeur est lancé par le shell Windows (`UseShellExecute`, fenêtre masquée), ce qui résout `code.cmd` et les App Paths ; chaque argument est entre guillemets doubles. La famille VS Code reçoit `-g chemin:ligne:colonne`.
- `OpenLink` ouvre `http` / `https` (`RequireWebLink`), et `file:` seulement pour un document local existant d'un type limité, jamais sur un partage réseau (`RequireLocalDocument`) ; tout autre schéma est refusé.
- `PathFallback` rend l'ancêtre existant le plus proche d'un chemin disparu, sinon le dossier utilisateur.

### Projects/

`ProjectCatalog` liste les projets du sélecteur (spec, §9) : premier niveau de la racine des projets puis de chaque autre dossier des projets (`additionalRoots` de `projects.json`, vide par défaut), hors `worktrees` et dossiers cachés, puis les worktrees, marqués comme `[wt]` dans le sélecteur WezTerm. `ProjectsSettingsRepository` lit `projects.json`.

- Racine introuvable ou inaccessible : message, les autres racines restent listées ; jamais d'exception vers le web. `SettingsService.Save` retire des autres dossiers les vides, les doublons et la racine principale.
- Le dossier des worktrees réglé est retiré des projets s'il est dans la racine. Un dossier mémorisé pour un projet n'apporte que ses vrais worktrees (`.git` fichier).

### Files/

Explorateur de fichiers et aperçu (spec, §3).

- `FileExplorer.List` ne lève jamais et liste tout (`.git` et fichiers cachés compris), avec un plafond et le total réel.
- Création et renommage exigent un nom valide (`RequireValidName`, aussi utilisé pour les worktrees) et n'écrasent jamais un élément ; un renommage de casse est accepté.
- Corbeille par `SHFileOperationW`, annulable, sans confirmation Windows puisque le web a confirmé.
- `ProjectFiles` (palette) : `git ls-files` sans supprimés, sous-modules ni dépôts imbriqués ; hors dépôt, parcours du disque limité en temps et en nombre.
- `ProjectSearch` (vue Recherche) : `git grep -z -n --column -I --untracked --max-count=200` à la racine du dépôt, `-F` ou `-P`, `-i` sans « Aa », `-w` ; code 1 = aucun résultat ; 2 000 résultats et 300 caractères par ligne au plus, délai de 2 minutes  ; avec `AllWorktrees`, un `git grep` par worktree (`WorktreeLister`, ni périmés ni absents, 20 au plus, le courant en premier), fichiers étiquetés par la branche du worktree, plafond partagé ; `search.run` → `search.results` ou `search.failed` (`SearchFeed`, seule la dernière requête est traitée). `FilePreview.Read` lit aussi le code (`PreviewTypes.IsCode`) en texte coloré sans version, donc en lecture seule ; `KindOf` (arbre, liens, écriture) ne change pas.
- `GitLineHistory` (historique d’une ligne) : `git blame --porcelain -L n,n` sur la copie de travail (SHA nul = ligne non validée), puis `git log -L <ligne d’origine>,<ligne d’origine>:<chemin d’origine> -s` depuis le commit d’origine, 20 commits au plus, avec pour chacun ses branches locales (`for-each-ref --contains`, 30 au plus) et la dernière référence `#n` ou `!n` de son message  ; avec une révision (`commit` de `lines.history`, sans espace ni « - » initial, 200 caractères au plus), `blame` lit la ligne dans cette révision, même si le fichier n’existe plus dans la copie de travail ; `lines.history` → `lines.read` ou `lines.failed` (`LineHistoryFeed`).
- Une image d'aperçu n'est jamais lue : elle est servie par `https://tily.files/…?v=<date de modification>`, pour contourner le cache. Le texte est plafonné, décodé selon le BOM, sinon en UTF-8 strict avec repli Latin-1 ; un fichier binaire est refusé ; la version est lue avant le contenu.
- `TextFileWriter.Save` refuse un fichier modifié ou supprimé après sa lecture, sauf `force`, et garde l'encodage et les fins de ligne détectés.
- `PreviewAddress` refuse `..`. `PreviewLinks` envoie http(s) au navigateur, un fichier à l'aperçu s'il est lisible, sinon à l'éditeur, un dossier à son README.

### Git/

Vue Git du panneau de droite (spec, §10) : `GitRunner` lance `git`, `GitStateReader` assemble l'état, les classes `Git*Commands` portent les opérations, `GitUndo` les annule.

- `git` vient du `PATH`, sinon de `Program Files\Git\cmd`. Trouvé dans le `cmd` de Git pour Windows, il est remplacé par `mingw64\bin\git.exe` avec l'environnement que posait le lanceur : un processus de moins par commande, hooks et `ssh` inchangés.
- Toujours `ArgumentList`. Seul l'affichage est neutralisé (`core.quotepath`, `color.ui`), plus `--no-optional-locks` pour qu'une lecture n'écrive jamais l'index ; `GIT_TERMINAL_PROMPT=0`, `GIT_EDITOR=true` et `GIT_MERGE_AUTOEDIT=no` empêchent toute attente de saisie. Configuration, hooks et gestionnaire d'identifiants de l'utilisateur s'appliquent.
- Les chemins passent par `--pathspec-from-file` avec `--literal-pathspecs` : ni limite de longueur, ni caractère de motif. `LC_ALL=C` seulement pour `for-each-ref`, dont le suivi est analysé.
- L'état est lu en parallèle ; `ReadWorkingTree` ne relit que `status`, ou rend `null` si HEAD, son amont ou l'opération en cours ont bougé. L'historique place l'arbre de travail en tête et chaque stash au-dessus de son commit de départ, et marque les commits qu'un push publierait en avance rapide.
- Un diff staged ou unstaged porte l'empreinte SHA-256 de son texte brut (`fingerprint`) ; décodé sans perte, il porte aussi ce texte (`patch`) pour « Copier le diff ».
- Toute opération destructrice exige `confirmed` côté hôte (`GitPaths.RequireConfirmation`), même si le web a déjà demandé.
- Lignes choisies : le diff brut est relu et refusé si son empreinte a changé, puis un patch partiel est reconstruit et appliqué par `git apply` (`--cached`, `--reverse`) ; l'abandon de lignes s'annule comme celui d'un fichier.
- Push avec `--porcelain` pour reconnaître un refus. `--force-with-lease` n'est accepté qu'après un refus de la même branche, avec confirmation. `PushUpTo` pousse une branche non courante, entière ou jusqu'à un commit, sans jamais proposer de push forcé.
- Pull `--no-rebase` si aucune stratégie n'est configurée, pour qu'un pull divergent n'échoue pas. Rebase jamais interactif. Cherry-pick et revert d'un merge par `-m 1`.
- Marquer résolu est refusé tant que des marqueurs de conflit restent (code `conflictMarkers`) ; une branche non mergée renvoie `notMerged` ; ces codes ouvrent une confirmation côté web.
- Résolveur de conflits : `GitConflictReader` lit les étapes 1 à 3 de l'index (`ls-files -u`, `cat-file`), décode chaque version comme l'aperçu (`TextFileWriter.Detect` ; binaire ou plus de 2 Mo : pas de vue en trois parties) et fait calculer par `git diff -U0` les écarts base → courante et base → entrante ; `GitMergeAligner` en tire les blocs (communs, changés d'un seul côté, identiques des deux côtés, en conflit), en groupant comme Git les écarts qui se chevauchent ou se touchent et en sortant d'un conflit ses lignes communes de début et de fin. `GitConflictSides` nomme les deux côtés selon l'opération (`MERGE_HEAD`, `onto` et `head-name` du rebase, `CHERRY_PICK_HEAD`, `REVERT_HEAD`). La lecture rend l'empreinte SHA-256 du fichier : `GitConflictCommands.Write` refuse un fichier modifié depuis (code `fileChanged`) ou un résultat qui contient des marqueurs, sauf `confirmed`, garde l'encodage et les fins de ligne du fichier puis le stage ; `Take` (`confirmed` exigé) fait `checkout --ours` ou `--theirs` puis `add`, ou supprime le fichier quand la version choisie n'existe pas.
- Stash de fichiers choisis : les autres fichiers staged quittent l'index le temps du stash puis y reviennent. `.gitignore` : chemins ancrés, caractères de motif échappés. Noms validés par `git check-ref-format` ; une référence qui commence par `-` est refusée.
- Suppression groupée : tout est vérifié avant la première suppression, branche courante refusée ; stashes supprimés du plus ancien au plus récent pour que les indices restants ne bougent pas.
- `GitUndoJournal` garde en mémoire la dernière opération par dépôt. `GitUndo` la défait : reset `--soft` après un commit, `--keep` après un merge, un pull, un rebase, un cherry-pick ou un revert, `read-tree` après un reset mixed, `stash create` pris avant un reset hard, `stash store` pour un stash supprimé, blobs sauvegardés pour un abandon. Elle est refusée si le dépôt a changé ou si un push a publié les commits ; les branches distantes supprimées ne sont pas restaurées.
- `GitAutoFetchSchedule` espace les fetchs automatiques par dépôt ; un fetch manuel réussi compte.

### Forge/

MR/PR GitHub et GitLab par les CLI `gh` et `glab` (spec, §10), derrière `ForgeService` et `IForgeProvider` (un fournisseur par hébergeur).

- Discussions : `ForgeDiscussions` lit les fils de revue d'une MR (`gh api graphql`, `reviewThreads` avec résolution, fichier, ligne et commentaires ; GitLab : `merge_requests/:iid/discussions`, notes résolubles hors notes système), 4 000 caractères par message au plus ; relais `forge.discussions` (`number`). Lecture seule. `Reply` et `Resolve` écrivent sur la forge : GitHub par les mutations GraphQL `addPullRequestReviewThreadReply` et `resolveReviewThread` (`gh api graphql`, champs bruts `-f`), GitLab par `glab api` (`POST …/discussions/<id>/notes`, `PUT …/discussions/<id>` avec `resolved=true`) ; identifiant de discussion sans espace ni « - » initial, réponse de 1 à 10 000 caractères ; `forge.reply` → `forge.replied`, `forge.resolve` → `forge.resolved`.
- CI : `ForgeChecks` lit les contrôles d'une MR (`gh pr checks <n> --json name,state,bucket,link`, lu même quand `gh` sort en 1 ou 8 ; « no checks reported » : aucun ; GitLab : jobs du dernier pipeline de la MR, échec toléré compté comme ignoré), l'état d'ensemble (échec, sinon en cours, sinon réussi) et la fin du journal d'un job (identifiant numérique seulement, lu en entier 64 bits pour GitLab ; couleurs ANSI et marqueurs de section GitLab retirés ; 200 lignes et 30 000 caractères au plus). Relais `forge.checks` (`number`) et `forge.checkLog` (`id`, `name`, `url`).
- Lots : `SessionModel.Batches` (`BatchModel`, `BatchTaskModel`) ; la validation garde 10 lots et 12 tâches par lot, ne laisse une tâche dépendre que de tâches placées avant elle (identifiants inconnus ou suivants retirés) et borne les zones (10, 60 caractères). L'outil MCP `tily_lot_propose` (`McpAtelier.LotPropose`, tâches en JSON) est traité par l'interface.
- Étapes d'une tâche : `TaskPlan` lit le transcript nommé par le fichier d'état du pane (`<données>/agents/<pane>.json`, identifiant de pane vérifié, fichier `.jsonl` existant, 50 Mo au plus) et rend les étapes du dernier plan `ExitPlanMode` approuvé (`tool_result` sans erreur) : points numérotés du premier niveau, sinon puces, sans emphase, 30 étapes de 300 caractères au plus ; relais `atelier.plan`. La tâche les garde (`TaskModel.Steps`, filtrées par la validation). L'outil MCP `tily_task_step` (`McpAtelier.TaskStep`) est traité par l'interface pour la tâche du pane appelant.
- Modèles de tâche : `TaskTemplates` (Atelier) lit les fichiers `.tily/modeles/*.md` du dépôt (30 au plus, triés par nom ; titre « # … » sinon nom du fichier, marqueur `<!-- plan d’abord -->`) et y ajoute trois modèles de Tily ; relais `atelier.templates` (`path` : dépôt).
- Essai d’intégration d’un lot : `BatchTrial.Run(worktree, branche d’essai, base, branches)` (`atelier.trial` → `atelier.trialRan` ou `atelier.failed`) n’agit que sur un worktree lié (`--git-dir` distinct de `--git-common-dir`), à sa racine, dont la branche courante est la branche d’essai, sans modification suivie ; il le remet sur la base (`reset --hard`) puis fusionne chaque branche (`refs/heads/…`, `merge --no-ff`) dans l’ordre du lot : `merged`, `included` (déjà dans la base), `conflict` (fichiers en conflit, 20 au plus, fusion annulée), `missing` ou `failed` (message, 300 caractères au plus) ; 1 à 12 branches. La session garde l’essai du lot (`BatchTrialStateModel` : dossier, branche, base, workspace, résultats bornés).
- Limite d'agents : `SettingsModel.MaxAgents` (`projects.json`, document de préférences), bornée par `AgentLimit` (3 par défaut, de 1 à 10). La file des tâches est dans la session (`SessionModel.TaskQueue`, `QueuedTaskModel`) : la validation retire les entrées incomplètes et en garde 20 ; une tâche qui n'a pas pu démarrer garde son `Error` (500 caractères au plus).
- Captures : `CaptureFiles` (Core) lit une capture du dossier `captures` des données par son seul nom de fichier (`capture-AAAAMMJJ-HHMMSS-mmm.png`, tout autre nom refusé : pas de lecture hors du dossier) pour `capture.read` ; la tâche garde ses captures (`TaskModel.Captures` : fichier, source, heure), et la validation retire les noms invalides et ne garde que les 20 dernières.
- La tâche d'un workspace garde le numéro de son issue (`TaskModel.Issue`, ramené à rien s'il n'est pas positif).
- Issues : `ForgeIssues` lit les issues ouvertes (`gh issue list --json …`, `--assignee @me`, `--search` ; `glab api projects/…/issues?scope=assigned_to_me|all&search=…`), 30 au plus, recherche coupée à 100 caractères ; `ForgeService.Issues` les rend avec le remote (`ForgeIssueListModel`), relayées par `forge.issues` (`enabled` : assignées à moi, `body` : recherche).
- Aucun jeton n'est saisi ni stocké : l'authentification est celle de la CLI. CLI absente : message avec la commande d'installation puis `auth login`.
- Hébergeur déduit de `origin` : GitHub pour `github.com` ; GitLab pour `gitlab.com`, un hôte `gitlab.*` ou un hôte déclaré dans la configuration de glab ; tout autre hôte est refusé.
- CLI lancées par `ArgumentList`, sans console ni invite, avec un délai de garde ; un corps JSON passe par l'entrée standard (`--input -`). `ForgeErrors` traduit les échecs : connexion, réseau, droits, limites, refus de l'hébergeur.
- MR/PR d'une branche gardées en cache, plus longtemps pour un échec. Les tâches les lisent avec les fusionnées (`withMerged` : `--state all` sur GitHub, `state=all` sur GitLab, fermées écartées), en cache à part ; les pastilles ne voient que les ouvertes. `Creatable` seulement si la branche n'a aucune MR/PR ouverte et n'est ni la base des worktrees ni la branche par défaut de `origin`.
- Formulaire : lectures parallèles, un échec partiel devient un avertissement. Cible par défaut : base des worktrees si elle est sur `origin` et diffère de la source, sinon branche par défaut de l'hébergeur.
- Création : branche non publiée refusée sans push demandé. Un échec après la création (assigné, labels, reviewers) ne l'annule pas : il devient un avertissement.
- Modification : MR/PR fusionnée ou fermée et changement de branche source refusés ; seul ce qui a changé est envoyé. Sur GitHub, l'échec de la requête principale arrête tout ; les échecs suivants deviennent des avertissements.

### Worktrees/

Gestion native des worktrees, au comportement de `wtr` / `rmwt` (spec, §10) : `WorktreeCreator`, `WorktreeRemover`, réplication de base (`IDatabaseReplicator`) et corbeille (`WorktreeTrash`).

- Hors du sélecteur de projets, le projet d'un dépôt est le dossier de premier niveau de la racine des projets, principale ou autre, la plus profonde qui contient son dépôt principal.
- `ClaudeLaunchCommand` construit la commande `claude` tapée dans Windows PowerShell 5.1 : premier message ramené à une ligne et borné, échappé pour la ligne de commande native (guillemets doubles, antislashs qui les précèdent ou terminent le message) puis entre guillemets simples, apostrophes typographiques doublées ; `--` le précède s'il commence par un tiret. Elle est calculée avant la création, pour qu'un message refusé ne laisse aucun worktree.
- `Plan` n'écrit rien. Une nouvelle branche est créée par `worktree add --no-track -b` après un fetch de la base : sans amont, le premier push la publie sous son nom.
- `worktree-projects.json` est protégé par un verrou statique, partagé dans le processus par toutes les instances de `WorktreeProjectsRepository`, car `WorktreeFeed` y écrit le dépôt et `SettingsService` le dossier.
- Ports : mêmes fichiers et même expression que `Invoke-RandomizeWorktreePorts`, port libre testé par `TcpListener`, remplacement délimité (jamais dans `15173` ni `1.5173`), BOM conservé.
- Base répliquée (PostgreSQL dans Docker ou SQL Server, détectée comme `ConvertTo-DbInfo`) : mot de passe PostgreSQL passé en variable d'environnement, jamais en argument ; noms et chemins SQL Server en paramètres ; identifiants et littéraux échappés. Une base cible existante est réutilisée ; une erreur de base n'est qu'un avertissement. Garde-fou : une base identique à celle du dépôt principal, ou celle d'un dépôt principal sans base connue, n'est jamais supprimée.
- Suppression : confirmation exigée, dépôt principal refusé. Le dossier est d'abord déplacé, instantanément, dans la corbeille cachée `.tily-corbeille` de son dossier parent, en quelques essais le temps que les panes fermés rendent leurs processus. S'il est verrouillé, rien n'est touché et l'erreur cite les processus trouvés par le Restart Manager. Suivent `worktree prune`, la base et `branch -D`.
- La corbeille est purgée par `cmd.exe /d /c rd /s /q` : sur un poste protégé par un antivirus, une suppression faite par Tily lui-même plafonne à quelques dizaines de fichiers par seconde, contre des milliers pour `rd`. `rd` ne suit pas les jonctions ; `robocopy /MIR` les suit et efface leur cible, d'où son rejet. Un chemin contenant `%` et ce que `rd` laisse passent par `LockedFolder.DeleteAll`.

### Atelier/

Missions de l'écran Atelier (spec, §11, « Écran Atelier ») : `MissionFolders` crée le dossier d'une mission dans le dossier de l'Atelier (`SettingsModel.AtelierRoot()` : réglage `atelierFolder` de `projects.json`, sinon `Documents\Atelier`), son `MISSION.md`, `agents\`, `résultats\`, tient `journal.md`, crée le dossier d'un agent avec son `AGENT.md`, et rédige la consigne du chef (livrable attendu selon le type de mission ; reprise et nouvelle exécution reçoivent le type dans `Scope`) et celle d'un agent.

- Nom de dossier : titre sans accents ni ponctuation, borné, suffixé `-2`, `-3` s'il existe. Titre, objectif, nom et consigne vides ou trop longs sont refusés en français (`MissionException`).
- Commande de lancement : `claude --permission-mode` selon l'autonomie (`bypassPermissions`, `acceptEdits`, `default`) ; un agent est lancé, comme le chef, dans le dossier de la mission, déjà approuvé par Claude Code au lancement du chef, et travaille dans son dossier `agents\<nom>` que lui donne sa consigne.
- `ClaudeFolderTrust` lit et écrit l'approbation des dossiers par Claude Code dans `~\.claude.json` (`projects[<chemin à barres obliques>].hasTrustDialogAccepted`) en gardant le reste du fichier ; un dossier est approuvé si lui ou un parent l'est, sauf le dossier personnel, dont Claude Code n'enregistre jamais l'approbation et que Tily refuse d'approuver. `atelier.root` rend le dossier de l'Atelier et son approbation ; `atelier.trust` n'approuve que le dossier de l'Atelier réglé, jamais un chemin venu de l'interface.
- `ClaudeHome` situe les fichiers de Claude Code : `CLAUDE_CONFIG_DIR` (son `.claude.json` et son `projects`) s'il est défini, sinon `~\.claude.json` et `~\.claude`. `ClaudeConversations` et `ClaudeFolderTrust` s'en servent ; les tests d'interface l'orientent vers le scratchpad pour ne pas écrire dans les fichiers de l'utilisateur. `atelier.claudeResume` rend `claude --resume <id>` pour une conversation enregistrée, sinon une erreur en français.
- `MissionSchedule` : récurrence d'une mission (`MissionRecurrenceModel` : `hour`, `day` à `HH:mm`, `week` un jour de 0, dimanche, à 6 et à `HH:mm`), prochaine échéance après la dernière exécution (`LastRunUtc`, sinon la création), missions dues d'une session. Une récurrence mal formée est retirée à la validation de la session.

### Turns/

Tours de l'agent (spec, « Tours de l'agent ») : `TurnRecorder` prend au début et à la fin d'un tour un instantané de la copie de travail (`WorkingTreeSnapshot`, index temporaire), calcule fichiers, statuts et lignes (`git diff --no-renames` entre les deux arbres) et garde les 50 derniers tours d'un dépôt dans `<données>\turns\<empreinte du dépôt>.json`. Un tour encore ouvert pour le même pane est remplacé au début suivant. Les instantanés sont retenus par des références `refs/tily/tours/<tour>/{avant,apres,retablir}` (une référence vers un arbre : ignorée par `git log --all` et par les vues Git de Tily, qui filtrent leurs espaces de noms, mais gardée par `git gc`), supprimées avec le tour. Chaque tour note l'origine de son worktree (date de création de `.git`) : les tours d'une autre origine sont écartés au chargement. Annuler et Rétablir refusent si un tour est ouvert dans le dépôt, si un instantané manque, ou si les fichiers du tour diffèrent de l'arbre attendu (`after` pour Annuler, `before` pour Rétablir) ; ils remettent chaque fichier et, sur une erreur, remettent les fichiers déjà touchés depuis l'instantané pris juste avant. Annuler prend d'abord l'instantané de rétablissement, puis remet chaque fichier du tour depuis l'arbre d'avant (`git restore --source=<arbre> --worktree`, sans toucher à l'index) ou le supprime s'il n'y existait pas ; Rétablir fait de même depuis l'instantané de rétablissement. Erreurs en français (`TurnException`). La revue accepte la portée `Turn` (une remarque y est ancrée sur le contenu du fichier dans l'arbre du tour, `git show`, et `MarkSent` n'y change pas `LastSentTree`) : `ReviewService.Open` compare alors les deux arbres du tour (`ReviewTurnRangeModel`, identifiants validés, `review.open` avec `commit`, `reference` et `title`) au lieu de la base et de la copie de travail. Le relais `TurnsFeed` (`turns.begin`, `turns.end`, `turns.list`, `turns.undo`, `turns.redo`) répond `turns.listed` ou `turns.failed` et annonce `turns.changed` (dépôt).

### Review/

Revue de branche (spec, §10, « Revue de branche ») : `ReviewService` (ouverture, diff d'un fichier, « vu »), `WorkingTreeSnapshot`, `ReviewBase`, `BranchReviewReader`, `ReviewStateRepository` (`reviews\<clé>.json`, une par dépôt et branche).

- Chaque ouverture prend un instantané de la copie de travail sans toucher l'index ni les fichiers : l'index est copié dans un fichier temporaire, `GIT_INDEX_FILE` le désigne (`GitRunner.WithEnvironment`), puis `add -A` et `write-tree` donnent un arbre, fichiers non suivis compris, `.gitignore` respecté. La revue compare deux objets Git (`diff --raw --numstat -z -M`), toujours vérifiés comme identifiants hexadécimaux, jamais des chemins ou des options.
- Base : base des worktrees sur `origin` puis en local (sauf la branche courante), branche visée par `origin/HEAD`, puis `main` et `master` ; le départ est leur `merge-base` avec HEAD. Sans base, le dernier commit.
- « Vu » retient le blob du fichier vu (`D:<blob>` pour une suppression) : un contenu différent redevient non vu. Le dernier résumé de chaque dépôt reste en mémoire pour marquer un fichier sans reprendre d'instantané. Fichier illisible : état vide, jamais d'exception ; verrou statique, partagé par les fenêtres.
- Remarques (`ReviewComments`) : texte non vide de 4 000 caractères au plus, plage de lignes de la nouvelle version, ancre des lignes visées lue dans la copie de travail (six au plus) ; refus en français (`ReviewException`). `Compose` rédige le message des brouillons, triés par fichier puis par ligne, sans rien changer ; `MarkSent` ne passe « envoyée » que les remarques réellement remises et retient l'arbre de l'instantané comme départ de « Depuis ma revue ».
- Suivi (`ReviewComments.Follow`, à chaque ouverture et changement) : les lignes citées sont cherchées dans la copie de travail, au plus près de leur place ; trouvées, la remarque y est déplacée (et enregistrée) et une remarque envoyée est « intacte », sinon « modifiée » ; une réponse de Claude la dit « traitée ». Le sort est calculé, jamais retenu.
- État de la revue d'une branche (feu vert) : `ReviewService.Status` (fichiers, vus, brouillons, remarques envoyées, suggestions) contre la base, sans remplacer le résumé de la revue ouverte ; relais `review.status`.
- Relecteur : `ReviewAgentRemarks.Suggest` ajoute une remarque au statut `suggested` (ancrée comme les autres, trente en attente au plus) ; elle n'est ni comptée dans les brouillons, ni envoyée, ni lue par `List`. Garder repasse par `ResendComment` (brouillon), écarter par `DeleteComment`. `ReviewReviewer` donne la commande du relecteur (`claude --permission-mode default --allowedTools …`, lecture et `tily_review_suggest` seulement) et sa consigne, faite de la portée du résumé en mémoire (`git diff <from> <to>`) et de `.tily/relecteur.md` (4 000 caractères au plus) ; le relais répond `review.reviewer` (`command`, `prompt`, `label`).
- Claude Code lit et répond par `ReviewAgentRemarks` (dépôt et branche du dossier de l'agent, sans le résumé en mémoire) : seules les remarques envoyées et non résolues acceptent une réponse.

### Clone/

Clonage d'un dépôt (spec, §9, « Cloner un dépôt ») : `CloneAddress`, `ClonePlanner`, `RepositoryCloner`, `CloneProgress`.

- `CloneAddress` n'admet que `https`, `http`, `ssh`, `git`, `file` et la forme `utilisateur@hôte:chemin` ; une adresse avec des blancs, qui commence par `-` ou contient `::` (assistant de transport comme `ext::`) est refusée, et `--` la sépare des options. `Suggestion` ne reprend du presse-papiers qu'une adresse de dépôt, jamais une autre page d'un hébergeur.
- `ClonePlanner.Plan` n'écrit rien : dossier parent (celui de la demande, sinon le dossier des projets), nom (celui de la demande, sinon déduit de l'adresse), refus d'un chemin relatif, d'un nom invalide (`RequireValidName`) ou d'un dossier existant. Le clonage replanifie avant de lancer Git.
- `git clone --progress` tourne en `LC_ALL=C` depuis l'ancêtre existant le plus proche du dossier parent, avec un délai de garde de deux heures ; `GitRunner` lit alors l'erreur standard au fil de l'eau (`GitProgressReader`), rapporte chaque ligne réécrite par `\r` et ne garde que les lignes finales pour la sortie d'un échec. `CloneProgress` traduit les étapes chiffrées et n'émet qu'un changement.

### Agents/

États des agents des panes (spec, §11) : fichiers `agents\<paneId>.json` écrits par un producteur externe (`AgentStateRepository`), un adaptateur par agent (`IAgentAdapter`), réunis par `AgentMonitor`.

- Un fichier d'état plus ancien que le shell du pane, illisible ou inconnu est ignoré : aucun état ancien ne passe pour vivant. Un pane dont le shell n'a aucun processus enfant perd son état.
- La seule présence d'un processus ne produit que « Inconnu ». Seul Claude Code a un producteur, ses hooks : son adaptateur reprend l'état rapporté, marqué `reported`, sinon rapporte « Inconnu » si un processus `claude` tourne ou si le registre des sessions trouve une session dans le pane. `reported` dit à l'interface qu'une session tourne au-delà de l'écran de confiance du dossier : elle n'écrit rien dans le prompt d'un Claude qui ne l'a pas.
- Aucun hook ne signale une interruption par Échap. `ClaudeSessionRegistry` lit le registre des sessions de Claude Code pour les PID du pane (PID réattribué écarté). Un registre passé à `idle` après le dernier état `working` ou `waiting` des hooks, et resté `idle` au-delà d'un court délai de grâce (le registre passe à `idle` juste avant le hook Stop), fait passer l'agent à « Terminé », message « Interrompu. », sans notification.
- `ClaudeHooksInstaller` fusionne ou retire les hooks de Tily dans `~\.claude\settings.json`, seulement sur clic dans Paramètres, en gardant le reste. Un groupe Tily se reconnaît au chemin de `tily-agent-state.ps1` ; `Status` exige chaque groupe avec son `matcher` et son `if` ; un fichier illisible n'est jamais réécrit. `RepointIfMissing` recale les hooks sur le script de cette copie quand le script déclaré a disparu (autre canal désinstallé) ; sinon `RefreshIfOutdated` complète au démarrage des hooks Tily déclarés par une version antérieure (événement, `matcher` ou `if` manquant) en gardant le script qu'ils utilisent déjà, si bien qu'une copie de développement ne détourne pas les hooks de la version installée. Le fichier suit `CLAUDE_CONFIG_DIR` (`ClaudeHome`).
- Compagnons chromatiques : `ShinyRoll` tire une chance sur 512 à partir des quatre premiers octets du SHA-256 de l'identifiant de session (nom du fichier `transcript`, lu par `AgentStateRepository`) ou de sous-agent, jamais par `GetHashCode`, qui change d'un processus à l'autre. Le tirage reste stable après un redémarrage ou une reprise ; `ClaudeCodeAdapter` marque `shiny` l'agent et ses sous-agents. `ShinyEncounterRepository` (`shiny.json`) compte chaque identifiant chromatique une seule fois et retient les 1 000 derniers vus ; un fichier illisible est mis en quarantaine, un fichier impossible à lire n'est pas réécrit pendant la session.
- `PreviewRequestRepository` consomme les demandes d'aperçu du hook dans l'ordre d'écriture et ignore un `.tmp` ou tout chemin qui n'est pas une page `.html` / `.htm` existante.

### Stats/

Statistiques et succès (spec, §3, « Ambiance ») : `StatCatalog` (libellé et famille de chaque statistique, celles que l'interface rapporte), `AchievementCatalog` (succès, seuil, cosmétique récompensé, cosmétiques offerts), `StatsRepository` (`stats.json`), `AgentStatsObserver`, `StatsTracker`.

- `StatsTracker` est la seule source des déblocages : chaque changement réévalue les seuils, enregistre aussitôt un succès atteint (date et marque « nouveau ») et le rend à l'appelant ; les compteurs sont écrits à chaque minute et à la fermeture. Le compteur de chromatiques n'est pas copié : il est lu dans `ShinyEncounterRepository`, et un chromatique déjà rencontré débloque son succès au premier changement.
- `AgentStatsObserver` compare deux évaluations successives des agents : fin d'un tour (hors interruption et hors premier état vu), sortie d'une attente, utilisation d'un outil quand l'agent principal récrit son état (`ReportedAtUtc`, date du fichier du hook, qui distingue deux `Bash` de suite) ou qu'un sous-agent change d'outil. Des écritures du hook plus rapprochées qu'une évaluation ne comptent qu'une fois : les compteurs d'outils sont des minorants. Sessions et sous-agents sont comptés une fois par identifiant, les 1 000 derniers étant retenus comme pour les chromatiques.
- Workspaces, onglets et panes créés sont déduits des sessions enregistrées par la fenêtre principale : la première amorce les identifiants connus, chaque suivante compte les nouveaux, onglets fermés compris, pour qu'un onglet rouvert ou revenu d'une fenêtre détachée ne compte pas.
- Jours : un jour compte à la première minute d'ouverture ; la série croît d'un jour sur l'autre et repart à 1 après un jour manqué, la meilleure série est gardée. Les minutes de minuit à 5 h comptent aussi à part.
- `LockedReason` refuse une tenue qui met un cosmétique verrouillé dans un emplacement où il n'était pas : un cosmétique verrouillé déjà enregistré reste accepté, pour être masqué sans être perdu.
- Un fichier illisible est mis en quarantaine ; un fichier impossible à lire n'est pas réécrit pendant la session. Un compteur dont la statistique n'existe plus (`LenientStringEnumConverter`) est ignoré à la lecture.
- Succès d'événement : un succès dont `Event` est renseigné (`noel`) ne récompense aucun cosmétique ; il part dans `EventAchievements` du snapshot, avec l'année de l'événement tirée de sa date (`SeasonCalendar.EventYear`), et `Secret` pour un succès caché. Leurs statistiques forment la famille `noel` : une statistique de cette famille n'augmente qu'en saison (`stats.add` hors saison est ignoré). `StatsTracker.Winter.cs` tient la journée en cours (`WinterStatsFileModel`) : tours, erreurs d'agent et sous-agents du jour, jours de push du 24 au 26 décembre. Une journée de décembre close avec au moins `WiseDayMinTurns` tours et aucune erreur compte une journée sage ; à partir du 27 décembre, la trêve est évaluée une fois par saison : aucun push du 24 au 26. Un commit le 24 décembre à partir de 20 h compte pour « Ho ho hotfix » ; le pic de sous-agents d'une même journée et le plus gros contexte ne comptent qu'en saison. `RaiseTo` élève une statistique de pic (cases ouvertes, cadeaux du traîneau) pour `SeasonFeed`.

### Season/

Saison de Noël (spec, §3, « Ambiance ») : `SeasonCalendar`, `EventCosmeticCatalog`, `SleighPlanner`, `SeasonTracker`, `SeasonRepository` (`season.json`, hors préférences exportées).

- `SeasonCalendar` : la saison est active si le réglage `Season.Enabled` l'autorise, du 30 novembre au 31 décembre inclus en heure locale, plus les dix premières minutes du 1er janvier pour les feux d'artifice. L'événement est « Noël <année> », l'année de décembre (le 1er janvier appartient à l'événement de l'année précédente). La dernière case ouvrable est le jour du mois en décembre borné à 24, aucune le 30 novembre.
- `EventCosmeticCatalog` : les 35 cosmétiques de l'événement `noel`, 24 du calendrier (case `Day`) et 11 exclusifs du traîneau (`Day` nul, rares ou légendaires). Aucun succès ne les récompense ; un cosmétique obtenu (`season.json`, date d'obtention) reste portable toute l'année.
- `SeasonTracker.OpenDoor` refuse en français hors saison, hors de 1 à 24 ou pour une case future ; une case passée reste ouvrable, une case déjà ouverte rend `AlreadyOpened` sans rien changer. Les cases ouvertes sont rangées par année de l'événement ; la case 24 déclenche aussitôt un passage du traîneau (`ChristmasEve`).
- Traîneau : au premier contrôle d'un jour de décembre, `SleighPlanner.Plan` tire jusqu'à 11 passages sur les jours restants du mois, au plus un par jour, jamais le 24 (réservé à la case 24), entre 9 h et 19 h. Les passages sont persistés. Un passage échu le jour même part au contrôle suivant, prochain lancement compris ; un passage d'un jour passé est reporté au premier jour libre à partir d'aujourd'hui. Un passage qui part expire le cadeau non ouvert du précédent et tire un exclusif parmi ceux pas encore obtenus : jamais de doublon, et plus aucun passage une fois les 11 obtenus (la case 24 passe alors sans cadeau). Le cosmétique n'est acquis qu'à `OpenGift`.
- `LockedReason` refuse une tenue qui ajoute un cosmétique d'événement non obtenu, en citant sa case ou le traîneau.

### Mcp/

Serveur MCP (spec, §11, « Pilotage par Claude Code (MCP) »), partie partagée par l'hôte et `tily-mcp.exe` : pipe nommé (`McpPipeServer`, `McpPipeClient`), déclaration dans Claude Code, noms et bornes des outils.

- Un pipe par instance : `tily-mcp-` et un hachage du dossier de données, résolu comme l'hôte (`TILY_DATA_DIR`, sinon `%LOCALAPPDATA%\Tily`).
- Pipe `CurrentUserOnly` des deux côtés : réservé au compte courant. `FirstPipeInstance` : une seconde instance sur le même dossier échoue au lieu de détourner les appels.
- Une connexion par appel, une ligne JSON dans chaque sens, appels servis en parallèle.
- Arguments vérifiés avant envoi : commande d'une ligne, dossier résolu par rapport au dossier de l'agent, adresse normalisée, capture `.png` dans un dossier existant, élément visé d'une seule façon (`BrowserTargets`), touche connue (`BrowserKeys`), direction de défilement.
- `ClaudeMcpInstaller` déclare le serveur `tily` dans `~\.claude.json` en gardant le reste ; une déclaration Tily se reconnaît à son exécutable `tily-mcp.exe` ; un serveur `tily` étranger n'est jamais remplacé ni retiré.

### Browser/

Panes navigateur (spec, §6, « Panes navigateur »), partie sans interface : adresses, journaux console et réseau, scripts de page, interactions pilotées par Claude Code.

- `BrowserAddress` complète une saisie (`localhost:5173`, une IP ou un nom sans point en `http://`, sinon `https://` ; chemin Windows en `file:///`) et n'admet que http, https, file et `about:blank`.
- `BrowserLog` garde console et réseau dans des tampons circulaires ; un numéro de chargement permet de ne lire que le dernier ; `ErrorCount` compte à l'arrivée, donc au-delà des tampons.
- `DevToolsConsole` ignore `Log.entryAdded` de source `network`, déjà dans le réseau ; `DevToolsNetwork` ne compte pas une requête annulée comme une erreur.
- `BrowserPageScript.Keys`, injecté dans chaque page, intercepte avant elle les combinaisons de Tily (`ShortcutRules.InterceptedChords`), calculées comme côté web (`keyChords.ts`), et les envoie à l'hôte (`tily.key`), sauf pendant une touche pressée par Claude (`window.__tilyDriving`).
- `BrowserPageDriver` construit les appels au script d'interaction (`BrowserPageElements` : rôles, noms, états, valeurs ; `BrowserPageActions` : plan de la page, recherche d'un élément, point visé, champ, défilement), installé une fois par document dans `window.__tilyDriver` et exécuté par `Runtime.evaluate`. Les références (`e12`) sont des `WeakRef` gardées dans la page, jamais dans le DOM ; un refus attendu revient en `{ error }` en français, lu par `BrowserPageResults`. Une valeur affectée à une liste déroulante passe par le setter du prototype, que les frameworks à état contrôlé (React) voient changer.
- `BrowserKeys` traduit une combinaison (`Ctrl+Shift+K`, alias français compris) en événements `Input.dispatchKeyEvent` : modificateurs pressés dans un ordre fixe, texte produit seulement sans Ctrl, Alt ni Meta.

### Shortcuts/

Raccourcis clavier (spec, §8, « Touche Leader ») : forme canonique et affichage français (`ShortcutChord`), catalogue des commandes aux identifiants de l'enum `Command` du web (`ShortcutCatalog`), règles (`ShortcutRules`), `shortcuts.json`.

- `Check` (enregistrement, import) refuse, et `Resolve` (lecture du fichier) écarte, une combinaison invalide, réservée, déjà prise ou égale au Leader ; les deux complètent par les défauts restés libres.
- Le fichier ne garde que les écarts aux défauts ; une valeur vide désactive le raccourci.

### Updates/

Mises à jour par les releases GitHub (spec, §13).

- Canal fixé à la compilation (`TILY_BETA`) ; le stable lit `releases/latest`, la bêta la dernière pré-release.
- Une release n'est acceptée que si son installeur porte le nom du canal, vient de `https://github.com/MaximeRazafinjato/tily/releases/download/` et a une empreinte `sha256:` publiée par GitHub. Le téléchargement va dans un `.part` haché au fil de l'eau, supprimé si l'empreinte diffère, renommé sinon.
- Versions comparées à la SemVer (`2.3.0-beta.2` < `2.3.0-beta.10` < `2.3.0`).
- `ReleaseNotes` rend chaque note en `ReleaseNoteModel` : une ligne « Titre — détail » (titre de 60 caractères au plus, détail non vide) est découpée au premier « — », toute autre ligne n'a pas de titre. Ce format reste lisible dans les versions antérieures, qui affichent la ligne entière.
- Historique des notes de version : `UpdateClient.HistoryAsync` lit jusqu'à 100 releases ; `ReleaseParser.ParseHistory` écarte les brouillons, les tags illisibles et, sur le canal stable, les pré-releases, sans exiger d'installeur ; `ReleaseNotes.Sections` découpe chaque corps par titre, introduction comprise, sans la section « Installation ». `UpdateFeed` garde la liste pour la session après la première lecture réussie.
- Notes depuis la version installée : quand une version plus récente est trouvée, `UpdateFeed` relit l'historique s'il ne la contient pas encore, puis `ReleaseHistory.Since` garde les versions plus récentes que la version installée et au plus égales à la nouvelle, de la plus récente à la plus ancienne ; elles partent dans `update.state` (`release.releases`), vide si l'historique est illisible.
- Copie installée reconnue à `unins000.exe` ; installation pour tous les utilisateurs si elle est sous `Program Files`.

### Activity/

`ProcessUsageSampler` mesure le processeur et la mémoire des processus de chaque pane (ceux de son Job Object et la console ConPTY de son shell, lue par `NtQueryInformationProcess` : `TerminalManager.ProcessIds`) et de Tily (`Tily.exe` et ses descendants hors des panes : WebView2, autres consoles). Il lit les compteurs par `IProcessProbe` (`WindowsProcessProbe` : instantané Toolhelp, `GetProcessTimes` et `NtQueryInformationProcess(ProcessVmCounters)`) ; le processeur est le temps consommé depuis la mesure précédente, ramené à la machine entière, nul à la première mesure d'un processus ; la mémoire est le jeu de travail privé (`VM_COUNTERS_EX2.PrivateWorkingSetSize`), comme le Gestionnaire des tâches, car le jeu de travail compte une fois par processus les DLL partagées de WebView2 et du runtime .NET. `ProcessClassifier` range chaque processus : sous `claude.exe`, un shell (`bash`, `sh`, `powershell`, `pwsh`) et ses descendants sont des commandes, tout autre processus un serveur MCP, `conhost.exe` reste à Claude ; hors de Claude, c'est le terminal. Sous Tily, un `msedgewebview2.exe` prend le rôle donné par `ActivityFeed` (renderer de l'interface, renderer des panes navigateur), sinon le moteur WebView2 (navigateur, GPU, utilitaires).

### StatusLog/

`StatusLogRepository` (`status-log.json`, entrées plafonnées, fichier illisible mis en quarantaine) et `UserErrorMessage.Of`, par lequel passe toute remontée d'erreur générique : le message d'une exception de Tily, déjà en français, ou, pour une exception d'entrée / sortie du framework, une phrase française suivie du détail système.

## Tily.Host

### Démarrage et fenêtres (`App`, `TilyWindow`, `app.manifest`, `Assets/`)

- Icône : une fenêtre créée pendant la saison (`HostServices.SeasonActive`) prend `Assets/TilyNoel.ico`, variante coiffée d'un bonnet générée par `scripts/generate-icon.js` (`TilyNoel`, `TilyBetaNoel`).
- `App` crée `HostServices` puis la fenêtre principale ; `HostServices.OpenDetached` ouvre une `TilyWindow` détachée, au curseur (60 % × 70 % de l'écran, curseur dans la barre de titre) ou, sans curseur, agrandie sur un autre écran s'il y en a un. `DisplayArea.FindAll()` se parcourt par index : son énumération par C#/WinRT lève « Classe non enregistrée ».
- Fermer la fenêtre principale ferme d'abord les fenêtres détachées, puis libère `HostServices` (terminaux, agents, MCP, installeur en attente).

- Barre de titre et fond de la WebView2 suivent la couleur de Tily (`ApplyWindowColors`), calculée dès la construction du pont puis à chaque changement.
- Dossier de données : `TILY_DATA_DIR`, réécrite en chemin absolu pour que le hook et `tily-mcp.exe` retrouvent l'instance, sinon `%LOCALAPPDATA%\Tily`, ou `%LOCALAPPDATA%\Tily Beta` en bêta (la variable est alors posée). Profil WebView2 de l'interface dans `WebView2\`.
- `--remove-claude-hooks` (désinstallation) retire hooks et déclaration MCP, sauf si l'autre canal est installé : il les reprendra à son prochain lancement.
- `app.manifest` : DPI `PerMonitorV2`, `longPathAware`.
- Aucun `KeyboardAccelerator` : les raccourcis sont interceptés par l'interface. Focus donné à la WebView2 dès sa création et à chaque activation, pour taper dans le terminal sans clic. `AllowDrop` : sans lui, WinUI ne transmet pas les glisser venus d'autres applications.
- WebView2 de l'interface : raccourcis du navigateur, menus contextuels, zoom et saisie automatique désactivés ; lecture du presse-papiers accordée d'office.
- Navigation hors de l'origine de l'application et nouvelle fenêtre refusées : un lien déposé ou un `window.open` ne remplace jamais l'interface. `https://tily.example/` est mappé sur `wwwroot/`, ou `TILY_WEB_DEV_URL` vise le serveur Vite.
- Fermeture en deux temps : la croix envoie `app.closing` ; la fermeture réelle vient de `window.close` ou d'un délai de garde, que `window.closeCancel` désarme ; un second clic pendant l'attente est ignoré.
- `BrowserLayer`, un `Canvas` au-dessus de l'interface, reçoit les WebView2 des panes navigateur. WinUI 3 ne sait pas rendre une WebView2 transparente : rien ne peut s'afficher par-dessus elles, si bien que l'interface les masque et montre leur capture pendant un menu, la palette ou un dialogue.
- Icônes versionnées, régénérées par `node scripts/generate-icon.js`, jamais pendant le build ; en bêta, `IconName` prend `TilyBeta.*`, copiées sous le nom `Tily.*`.

### Pont (`HostServices`, `PaneRouter`, `HostBridge`, `HeldPanes`, `BackgroundQueue`, `PaneOutputBuffer`)

- `HostServices` porte ce que partagent les fenêtres : réglages, `TerminalManager`, agents, MCP, demandes d'aperçu, mises à jour et registre des fenêtres. Chaque fenêtre a son `HostBridge` (rôle principal ou détaché) et ses propres feeds d'interface (explorateur, aperçu, Git, MR/PR, worktrees, clonage, navigateur, couleurs, notifications, journal).
- `PaneRouter` sait quelle fenêtre possède chaque terminal (celle qui l'a créé, puis celle qui l'a reçu) et tient les tampons de sortie : sortie, dossier courant, fin du shell, états d'agents, demandes d'aperçu et appels MCP vont à la fenêtre du pane. Une frappe, un redimensionnement, un acquittement ou une fermeture venus d'une autre fenêtre sont ignorés ; `terminal.create` d'un pane déjà ouvert ailleurs est refusé.
- Transfert : `terminal.hold` retient la sortie des panes (`HeldPanes`) et répond `terminal.held` après tout ce qui est déjà parti, pour que le texte sérialisé ensuite par le web soit complet ; `window.transfer` donne les panes à la fenêtre visée (fenêtre nommée, fenêtre de Tily sous le curseur, sinon nouvelle fenêtre détachée), qui les retient jusqu'à `terminal.adopted`, puis vide leur sortie et leurs événements retenus. Un transfert refusé (dépôt sur la fenêtre d'origine) ou en échec relâche la retenue ; `window.transferred` répond toujours.
- Aperçu du glisser : tant que le pointeur est hors de sa fenêtre, le web envoie `window.dragMove` ; l'hôte déplace une `DragGhostWindow` (fenêtre WinUI sans bordure, toujours au premier plan, montrée sans activation, absente de la barre des tâches, décalée du curseur pour ne pas gêner `WindowFromPoint`) et envoie `window.dragOver` à la fenêtre de Tily survolée, `window.dragLeave` quand il la quitte. `window.dragEnd` et tout transfert masquent l'aperçu ; elle est fermée avec `HostServices`, sinon le processus ne se terminerait pas.
- Une fenêtre détachée n'enregistre rien (`session.save` et `text.save` ignorés, journal en mémoire) et refuse les Paramètres, les préférences et les mises à jour ; elle reçoit `settings.result` à chaque enregistrement des réglages. `app.closing` de la fenêtre principale porte les onglets détachés (`window.summary` de chaque fenêtre détachée).

- `HostBridge` désérialise chaque message en `BridgeCommandModel` et le route par type ou par préfixe vers un feed ; un type inconnu remonte en `error`. Ses `JsonOptions`, celles de la session sans indentation, servent à tout message vers le web et aux comparaisons « résultat inchangé » des feeds.
- Le thread UI, par lequel passent chaque frappe et son écho, ne fait ni écriture disque ni lecture lente. `session.save` et `text.save` (décodé dans la file, car c'est le plus gros message) partent dans une file d'écriture ordonnée, vidée avant la fermeture ; chaque feed a ses propres files (`BackgroundQueue` : un travail à la fois, dans l'ordre). Une exception dans une file remonte en `error`.
- La sortie des terminaux est décodée par pane (`PaneOutputBuffer`, UTF-8 incrémental) et vidée en une passe sur le thread UI. Contre-pression : au-delà d'un volume non acquitté par `terminal.ack`, le thread de lecture du pane attend, ce qui ralentit le programme au lieu de saturer la WebView2.
- `terminal.drop` apporte les fichiers en objets joints (`CoreWebView2File.Path`). `terminal.dropPath` n'accepte qu'un chemin absolu existant, vérifié hors du thread UI à cause des partages réseau ; sinon `error` sans pane, pour ne pas marquer le terminal en échec.
- `settings.save` applique aussitôt : shells des prochains terminaux (les shells lancés ne bougent pas), éditeur, racine des projets, historique, vérification des mises à jour (minuteur réarmé seulement si le réglage change), raccourcis des panes navigateur. L'import ne fait que lire : l'appliquer passe par `settings.save`, qui remplace toute la configuration sans fusion.
- `app.hello` porte l'`InformationalVersion` de l'assembly `Tily`, sans suffixe de révision (`x.y.z-beta.n` en bêta).

### Agents et notifications (`AgentStateFeed`, `hooks/tily-agent-state.ps1`, `PreviewRequestFeed`, `AttentionNotifier`)

- `AgentStateFeed`, partagé, purge tous les états au démarrage seulement ; chaque fenêtre ne reçoit dans `agent.states` que les panes qu'elle possède, renvoyés après chaque transfert ; `terminal.create` et `terminal.close` ne suppriment que les fichiers du pane, sous-agents compris. Il évalue `AgentMonitor` hors du thread UI, sur un minuteur non réentrant avancé après un changement du dossier `agents`, et n'envoie `agent.states` que si le résultat change. Chaque évaluation ne prend qu'un instantané des processus du système (`TerminalManager.Probes`). Tant que l'ambiance et les compagnons sont activés, chaque évaluation enregistre les chromatiques jamais vus et envoie `companions.shiny` à la fenêtre de leurs panes, un message par fenêtre ; `settings.result` porte le compteur (`shinyEncounters`).
- `tily-agent-state.ps1`, copié à côté de `Tily.exe`, écrit l'état du pane `TILY_PANE_ID` (rien sans lui) dans `agents\` du dossier de données (`TILY_DATA_DIR`), tous deux hérités du shell : `SessionStart` inconnu ; `UserPromptSubmit` et `PostToolUse` en cours, ce dernier avec le nom de l'outil (`tool`) ; `PermissionRequest`, `PreToolUse` sur `AskUserQuestion` et `Notification` d'attente réelle en attente (`idle_prompt` est ignorée pour ne pas confondre attente et fin de tour, et une notification n'écrase pas une attente de `PermissionRequest`) ; `Stop` terminé ; `StopFailure` erreur ; `SessionEnd` suppression, sous-agents compris. Un hook qui porte `agent_id` (caractères limités à `[A-Za-z0-9_-]`) vient d'un sous-agent : `SubagentStart` écrit `<paneId>.sub.<agentId>.json` (`type`), son `PostToolUse` y met l'outil sans toucher l'état principal, sauf pour sortir d'une attente, et `SubagentStop` le remplace par un marqueur `.stopped`, que respecte un `PostToolUse` du même sous-agent arrivé en retard (les hooks tournent en parallèle) et qu'`AgentStateRepository` respecte aussi ; un `Stop` qui porte `background_tasks` retire les sous-agents qui n'y sont plus en cours ; un fichier par sous-agent, car ils tournent en parallèle, et aucun retrait au `Stop`, car un sous-agent d'arrière-plan survit à la fin du tour. `AgentStateRepository` les rend dans `subagents`, dans l'ordre de création. Chaque état principal porte aussi `transcript` (`transcript_path`) : `ClaudeTranscriptReader` lit les 512 derniers Ko de ce `.jsonl`, gardés en cache tant que sa taille et sa date ne changent pas, et rend dans `contextTokens` le contexte de la dernière réponse de l'agent principal (`input_tokens` + `cache_creation_input_tokens` + `cache_read_input_tokens`, sous-agents écartés). Messages français fixes, sauf la question d'`AskUserQuestion`. BOM UTF-8 obligatoire : sans lui, Windows PowerShell 5.1 lit mal les accents.
- Aperçu : un second groupe `PreToolUse` (`Bash`, `"if": "Bash(start *)"`) ne lance PowerShell que si une sous-commande est `start`. Pour une page `.html` / `.htm` existante, le script dépose une demande dans `previews\` (`.tmp` puis renommage) et refuse la commande avec une raison en français : Tily a ouvert la page, relancer le reste sans ce `start` (le hook ne peut laisser passer une partie d'une commande composée). Tout autre cas passe sans réponse. `PreviewRequestFeed` relaie chaque demande en `preview.requested`.
- `AttentionNotifier` passe par `ToastNotifier` (`Windows.UI.Notifications`) après inscription de l'identifiant d'application sous `HKCU\Software\Classes\AppUserModelId`, car `AppNotificationManager` du Windows App SDK échoue en déploiement autonome. Fenêtre active : rien, sauf test et fin d'agent. Sinon clignotement, son et notification, une par pane ; un `.wav` est joué par `PlaySound`, la notification restant muette. Un clic ramène la fenêtre du pane et envoie `agent.join` ; seule la fenêtre principale vide l'historique des notifications à sa fermeture, une fenêtre détachée ne retire que les siennes. Inscription impossible : clignotement et son seuls, signalés dans `settings.result`.

### Explorateur et aperçu (`FileExplorerFeed`, `ExplorerGitMarks`, `FilePreviewFeed`)

- `files.watch` remplace l'ensemble des dossiers surveillés (un `FileSystemWatcher` non récursif chacun). Le premier, racine de l'arbre, est confié à `ExplorerGitMarks`, qui a sa propre file pour ne jamais retarder les listings et un seul `git status` en attente ; ses chemins partent du dossier affiché (`rev-parse --show-prefix`), pour qu'une jonction ou un lecteur `subst` garde ses marques.
- `files.search` a sa file ; une nouvelle recherche annule la précédente. `files.openAt` préfère le chemin plus long à espaces dont le lien a été raccourci, s'il existe exactement.
- Pages HTML de l'aperçu : servies par `WebResourceRequested` sur `https://tily.files/*` avec `CoreWebView2WebResourceRequestSourceKinds.All` (sans lui, feuilles de style et scripts de la page ne se chargent pas), types limités, sinon 404. La page vit dans une iframe isolée (origine opaque, sans accès au pont) ; `FrameNavigationStarting` n'y laisse charger que le document affiché et traite un clic sur un lien comme `preview.follow`.

### Git et MR/PR (`GitFeed`, `GitOperationRunner`, `GitWatcher`, `ForgeFeed`)

- Trois circuits : état et historique ; diff et détail, pour qu'un clic n'attende pas un rafraîchissement ; opérations une par une dans `GitOperationRunner`, pour lire pendant un push.
- Un changement de la copie de travail ou de l'index ne relit que `status`. Un signal du watcher antérieur au début de la dernière lecture de même portée est ignoré : une opération de Tily ne déclenche pas deux rafraîchissements. Sans changement, `git.changed` fait recharger un diff ouvert.
- `GitOperationRunner` garde l'annulation et l'autorisation de push forcé par dépôt et branche (levée par un refus, retirée après un push réussi). « Commit et push » journalise le commit avant le push. Le fetch automatique, demandé quand le dépôt suivi change, reste silencieux en cas d'échec : ni `git.done` ni `git.failed`.
- `GitWatcher` ne retient, dans le dossier Git et le dossier commun, que `HEAD`, `index`, `refs`, `packed-refs`, les marqueurs d'opération et les fichiers des worktrees : un `wtr` tapé au terminal apparaît aussitôt, sans rafraîchir à chaque `index` d'un autre worktree ; `.lock` ignorés. Dans la copie de travail, une écriture sous un dossier `bin`, `obj`, `node_modules`, `.vs` ou `dist` est ignorée : un build ne déclenche pas de `git status` en rafale.
- `ForgeFeed` a trois files (listes, pastilles, formulaire), pour qu'une liste lente ne retarde pas les pastilles ; toute exception devient l'`error` de la réponse, pour que le web n'attende jamais.

### Worktrees (`WorktreeFeed`)

- L'hôte ne crée ni ne ferme jamais de workspace : il annonce `worktrees.created` dès que le dossier existe, puis réplique la base pendant que le web ouvre le workspace et lance `pnpm install`.
- Dossier d'un worktree : celui de la demande, sinon celui mémorisé pour le projet, sinon celui des Paramètres ; choisir celui des Paramètres oublie celui du projet.
- Création et suppression passent une à une ; la purge de la corbeille a sa propre file, après `worktrees.done`, sans retenir les opérations suivantes.
- `worktrees.done` ou `worktrees.failed` termine toujours une opération, exception imprévue comprise. Le numéro `request` est renvoyé dans chaque message, pour que le serveur MCP suive ses opérations.

### Clonage (`CloneFeed`)

- Plans et suggestions dans une file, clonages un à un dans une autre ; `clone.done` ou `clone.failed` termine toujours un clonage, exception imprévue comprise, avec le numéro `request` de la demande.
- Les dossiers parents proposés (`roots`) sont le dossier des projets puis ses autres dossiers (`ProjectsRoots()`) ; le premier est le dossier par défaut.
- L'hôte ne crée aucun workspace : `clone.done` donne le dossier, le nom et les commandes `claude` et `pnpm install` à lancer, que le web ouvre.

### Captures (`CaptureFeed`)

- `capture.window` rend l'image PNG de la WebView2 de l'interface (`CapturePreviewAsync`, sur le fil de l'interface), que la page recadre ; `capture.save` écrit une image annotée (base64, 20 Mo au plus) dans `<données>\captures\capture-<date>.png` et rend son chemin. Réponses `capture.taken`, `capture.saved` ou `capture.failed` en français.

### Atelier (`AtelierFeed`)

- `atelier.create` et `atelier.agent` passent dans une file et répondent `atelier.created` ou `atelier.agentCreated` (dossier, nom, commande, consigne), ou `atelier.failed` en français ; `atelier.journal` ajoute une ligne au journal d'une mission. `atelier.resume` rend la commande de reprise d'un pane (`--resume` seulement pour un identifiant au format GUID dont `ClaudeConversations` trouve le transcript, `~\.claude\projects\*\<id>.jsonl`) et, pour le chef, sa consigne de reprise, ou sa consigne complète si la conversation n'a pas été enregistrée ; la reprise est notée au journal. `atelier.rerun` note une exécution planifiée ou manuelle au journal et rend la commande d'un chef neuf et sa consigne d'exécution (`RunPrompt`).
- Échéancier : la fenêtre principale garde la dernière session enregistrée (ou chargée) et vérifie chaque minute `MissionSchedule.Due` ; elle envoie `atelier.due` une seule fois par mission tant que sa dernière exécution n'a pas changé.
- L'identifiant de session Claude d'un agent (`PaneAgentModel.SessionId` : nom du transcript donné par le hook, sinon `sessionId` du registre des sessions de Claude Code) part avec son état ; la session ne garde `PaneModel.ClaudeSession` que s'il a la forme d'un GUID, car il entre dans une ligne de commande.

### Revue (`ReviewFeed`)

- Ouvertures et « vu » dans une file, diffs dans une autre, pour qu'un diff n'attende pas un instantané. Chaque réponse porte le numéro `request` de la demande ; toute exception devient `review.failed`, en français.

### Serveur MCP (`McpFeed`)

- Le pipe n'est ouvert que si le serveur est déclaré ; au démarrage, la déclaration est recalée sur cette copie si l'exécutable déclaré a disparu.
- Chaque appel devient `mcp.request`, envoyé à la fenêtre du pane appelant et terminé par `mcp.response` ; avant `app.ready`, il échoue (« Tily démarre encore »). Le pane appelant vient de `TILY_PANE_ID`, hérité par Claude Code puis par `tily-mcp.exe`. L'attente se fait sur le pool de threads.
- Délais de réponse : 10 s par défaut ; délai demandé plus 5 s pour l'attente d'un motif ; 125 s pour `run`, `interrupt` et `close`, qui peuvent attendre l'accord de l'utilisateur ; 10 min pour créer ou supprimer un worktree ; 60 s pour les outils navigateur qui attendent une navigation, une capture ou une action dans la page.
- La réponse de `layout` reçoit la branche de chaque pane.
- Les outils de l'Atelier (`McpAtelier`) sont relayés à l'interface ; `tily_agent_wait` attend jusqu'à 30 minutes (10 par défaut) et l'hôte lui accorde ce délai plus une marge, `tily_agent_start` 30 secondes.
- Les outils de revue (`McpReview` : `reviewRemarks`, `reviewReply`, `reviewSuggest`) sont traités dans l'hôte (`McpReviewTools`), avant tout relais à l'interface : la logique est dans `Tily.Core/Review`. Une réponse diffuse `review.changed` (dépôt) à toutes les fenêtres, qui relisent une revue ouverte sur ce dépôt.

### Panes navigateur (`BrowserFeed`, `BrowserView`, `BrowserDevTools`, `BrowserNavigations`, `BrowserDriver`, `BrowserInput`)

- `browser.*` est routé avant tout autre traitement. Une `BrowserView` par pane, avec le profil WebView2 distinct `browser` : cookies et sessions séparés de l'interface et conservés. Saisie automatique et mots de passe y restent actifs.
- Les récepteurs d'événements DevTools sont gardés dans un champ : sinon le ramasse-miettes les libère et la collecte s'arrête sans bruit. `browser.state` regroupe les changements du nombre d'erreurs, pour qu'une page qui inonde sa console n'inonde pas le pont.
- Une vue masquée depuis 30 s passe en `MemoryUsageTargetLevel.Low` puis `TrySuspendAsync` ; elle est reprise (`Resume`, niveau `Normal`) dès qu'elle est réaffichée ou qu'une commande passe par `Require`, et la suspension est réarmée tant qu'elle reste masquée.
- La vue masquée est placée hors champ le temps d'une capture ou d'une action (`DriveAsync`, qui les exécute une à une par vue) ; `browser.snapshot` donne l'image instantanée que l'interface montre à la place de la vue masquée.
- `BrowserDriver` enchaîne les actions de Claude : clic, double clic et molette par `Input.dispatchMouseEvent`, saisie par `Input.insertText`, touches par `Input.dispatchKeyEvent` (`BrowserInput`). Des coordonnées visent la page émulée au viewport de la capture le temps de l'action. Une action suivie d'une navigation l'attend (`BrowserNavigations.FollowAsync`) ; la page n'a pas besoin du focus Windows, que l'utilisateur garde.
- `BrowserPointer` (`browser.point`) injecte dans la page un script qui surligne l'élément survolé, avale le clic et rend la description de l'élément cliqué (sélecteur court, balise, texte, composant React lu sur la fibre, taille, début du HTML) par `chrome.webview.postMessage`, ou rien sur Échap. `BrowserView` n'accepte ce message que pendant un pointage qu'il a lancé, puis envoie `browser.pointed`. Le mode d'inspection du protocole DevTools (`Overlay.setInspectMode`) a été écarté : un clic synthétique ne le déclenche pas.
- Une fenêtre demandée avec taille ou position (popup de connexion MSAL) s'ouvre dans une fenêtre WebView2 qui partage la session et garde `window.opener` ; toute autre devient `browser.newPane`.
- `tily.key` rend le focus à l'interface puis devient `browser.key` ; quand les raccourcis changent, le script est réinscrit et rejoué.

### Statistiques et succès (`StatsFeed`)

- Partagé par les fenêtres (`HostServices.Stats`), il tient le `StatsTracker`. Il reçoit les évaluations d'agents (`AgentStateFeed`, après l'enregistrement des chromatiques, même quand l'état envoyé ne change pas), les sessions enregistrées par la fenêtre principale, les opérations Git réussies (`GitOperationRunner` : commit, push, commit et push, marquer résolu, résolveur, version gardée), les MR/PR créées (`ForgeFeed`), les worktrees créés (`WorktreeFeed`) et, de l'interface, `stats.add` pour les seules statistiques qu'elle observe (`StatCatalog`), refusé sinon.
- Un minuteur d'une minute compte le temps d'ouverture et écrit les compteurs. `achievements.state` part vers toutes les fenêtres au plus une fois par seconde, seulement si la révision du tracker a changé ; `achievements.unlocked` part vers la fenêtre principale.
- `appearance.projectOutfit` passe par `LockedReason` de `StatsFeed` puis de `SeasonFeed` : un refus remonte en `error`, en français, avec le succès, la case du calendrier ou le traîneau.

### Saison de Noël (`SeasonFeed`)

- Partagé par les fenêtres (`HostServices.Season`), il tient le `SeasonTracker` avec le mode du réglage en cours. Un minuteur de 30 s, et l'`app.ready` de la fenêtre principale, contrôlent les passages du traîneau : `season.sleigh` part vers la fenêtre principale. `season.state` part vers toutes les fenêtres quand l'état, le jour, le mode ou l'activité de la saison change ; un enregistrement des réglages le réévalue.
- `season.openDoor` répond `season.doorOpened` à la fenêtre qui l'envoie et élève `adventDoors` ; `season.giftOpened` répond `season.giftReceived` et élève `sleighGifts` ; `season.sleighClicked` compte `sleighGreetings`. « Tout débloquer » et la remise à zéro des succès s'appliquent aussi à la saison.
- Les succès d'événement débloqués partent en `events.unlocked` vers la fenêtre principale, à côté de `achievements.unlocked`.

### Couleurs (`AppearanceFeed`)

- Le thème ne dépend que des réglages : calculé au démarrage, recalculé à chaque enregistrement, `appearance.theme` seulement s'il change.
- `appearance.projects` (dossier du pane actif de chaque workspace et de chaque pane d'agent) est résolu dans sa propre file, car trouver le projet lit le disque ; `appearance.projectsResolved` ne part que si le résultat change, et `app.hello` remet ce filtre à zéro.
- `appearance.projectColor` et `appearance.projectOutfit` n'écrivent que `appearance.json` puis renvoient les projets ; un enregistrement des réglages les renvoie aussi.

### Mises à jour et journal (`UpdateFeed`, `StatusLogFeed`, `PathPicker`)

- Rien n'est téléchargé sans `update.install`, refusé pour une copie non installée ; l'installeur va dans `updates\`, vidé au démarrage. `update.apply` exige que l'installeur vérifié existe encore ; il n'est lancé qu'à la fin de `HostBridge.Dispose`, terminaux arrêtés, attend la fin de Tily puis relance `Tily.exe` avec les droits de l'utilisateur d'origine.
- `StatusLogFeed` écrit par la file de la session ; un échec d'écriture n'est signalé qu'une fois jusqu'à la prochaine réussite, car ce message, lui-même journalisé, relancerait une boucle d'échecs.
- `PathPicker` : sélecteurs natifs ; une annulation n'envoie rien.

### Activité (`ActivityFeed`)

- Partagé par les fenêtres (`HostServices.Activity`), il ne mesure que tant que l'interface y est abonnée : `activity.subscribe` lance une mesure immédiate puis une toutes les 2 secondes, `activity.unsubscribe` l'arrête ; les abonnements sont comptés par fenêtre et une fenêtre fermée se désabonne. Chaque mesure est envoyée à chaque fenêtre abonnée en `activity.state`, qui n'en affiche que ses onglets (processus par pane, puis processus de Tily). Une erreur système sur un processus qui disparaît n'interrompt pas la boucle.
- Tant qu'une fenêtre est abonnée, il écoute `ProcessInfosChanged` de son environnement WebView2 et relit `GetProcessExtendedInfosAsync` (`WebViewProcessRoles`) : un renderer dont une frame est à l'origine de l'interface (`TilyWindow.IsInterfaceUrl`) est l'interface, tout autre renderer avec des frames une page de pane navigateur.

## Règles

- L'hôte est la source de vérité de la session persistée : il valide la session complète envoyée par le web avant de l'écrire. Chaque `session.save` ou `text.save` répond `session.saved` ou `session.saveFailed`, sans faire tomber la session en cours.
- Un fichier mis en quarantaine (session, texte, journal) est signalé par `recovery` dans `app.hello` et reste à côté pour récupération.
- Le texte restauré n'est qu'un affichage : les shells sont relancés neufs, aucune commande n'est rejouée.
- Fermer un pane, un onglet, un workspace ou l'application termine tout l'arbre de processus par son Job Object ; aucun service persistant ne reprend agents ou serveurs. L'hôte n'arrête rien avant `terminal.close` ou `window.close` : le web confirme d'abord, à partir de `terminal.activityResult` ou de l'activité portée par `app.closing`.
- Le shell reçoit `TILY_TERMINAL=1`, `TILY_PANE_ID` et `TERM_PROGRAM=TilyTerminal` ; toute variable `WEZTERM_*` est retirée.
- `wtr` / `rmwt` tapés au terminal : l'hôte ne rejoue aucun effet. Après `wtr`, seul l'OSC 7 du prompt (`terminal.cwd`) suit. À chaque `terminal.cwd`, l'hôte vérifie le dossier de toutes les sessions et envoie `terminal.pathMissing` pour celles dont le dossier a disparu ; de même à `terminal.create`, le shell démarrant alors dans le dossier utilisateur. Aucun pane ni workspace n'est fermé ou créé automatiquement.
- Seul l'échec d'une commande `terminal.*` porte le `pane` dans `error`, et le web affiche alors un état local au pane ; ailleurs, `error` ne cite pas de pane, pour ne jamais présenter un shell vivant comme arrêté.

## Contrat du pont

Les types TypeScript sont dans `web/src/bridge/` : `messages.ts` (application, session, réglages, terminaux, agents, projets, explorateur), `achievementMessages.ts`, `seasonMessages.ts`, `windowMessages.ts`, `appearanceMessages.ts`, `gitMessages.ts`, `forgeMessages.ts`, `worktreeMessages.ts`, `cloneMessages.ts`, `previewMessages.ts`, `mcpMessages.ts`, `browserMessages.ts`, `reviewMessages.ts`, `updateMessages.ts`, `statusLogMessages.ts`. Les champs se lisent là et dans les modèles C#. Toute évolution se fait des deux côtés dans le même commit.

### Web → hôte

- Application : `app.ready` (interface prête : `app.hello` en retour, appels MCP acceptés), `window.title` (titre « workspace › onglet »), `window.close` (fermeture réelle, disposition et texte envoyés), `window.closeCancel` (fermeture annulée).
- Session : `session.save` (session complète), `text.save` (texte des panes modifiés et panes à garder).
- Saison de Noël : `season.openDoor` (case du calendrier, `day`), `season.giftOpened` (cadeau du traîneau ouvert, `pass`), `season.sleighClicked` (traîneau salué).
- Statistiques et succès : `stats.add` (statistique observée par l'interface), `achievements.seen` (cosmétique gagné survolé), `achievements.unlockAll`, `achievements.reset` (panneau admin, fenêtre principale).
- Réglages : `settings.get` (demande `settings.result`), `settings.save` (enregistre et applique), `settings.export` (sélecteur puis export), `settings.import` (sélecteur puis lecture sans écriture), `appearance.fontSize` (taille du texte choisie dans la palette), `appearance.ambianceEnabled` (ambiance activée ou coupée par sa commande), `appearance.importMedia` (image ou vidéo de l'ambiance à copier), `appearance.projects` (dossier du pane actif de chaque workspace et de chaque pane d'agent), `appearance.projectColor` (couleur d'un projet, vide pour la retirer), `appearance.projectOutfit` (tenue des compagnons d'un projet), `dialog.pick` (sélecteur natif), `agents.installHooks`, `agents.removeHooks` (hooks Claude Code), `mcp.install`, `mcp.remove` (déclaration du serveur MCP).
- Attention : `attention.raise` (attente ou fin d'agent non acquittée), `attention.flash` (fin d'une commande longue), `attention.test` (aperçu d'une notification avec les réglages en cours d'édition).
- Terminaux : `terminal.create` (lance le shell, commande initiale facultative), `terminal.input` (frappe), `terminal.resize` (dimensions), `terminal.ack` (caractères affichés, contre-pression), `terminal.close` (arrête le pane et ses processus), `terminal.activity` (programmes encore actifs ; `request` distingue le serveur MCP de la confirmation de fermeture), `terminal.drop` (fichiers déposés, en objets joints), `terminal.dropPath` (chemin d'une ligne de l'arbre des fichiers).
- Projets et contexte : `projects.list` (projets du sélecteur), `projects.repositories` (dépôts d'un projet), `projects.rememberRepository` (dépôt par défaut d'un projet), `context.query` (contexte Git du dossier d'un pane), `context.open` (dossier dans l'éditeur ou l'Explorateur), `link.open` (lien d'un terminal hors de Tily).
- Explorateur : `files.watch` (dossiers affichés, le premier étant la racine), `files.refresh` (relit dossiers et marques Git), `files.open` (éditeur), `files.openAt` (lien `chemin:ligne:colonne` d'un terminal), `files.reveal` (Explorateur Windows), `files.search` (fichiers du projet pour la palette), `files.create`, `files.rename`, `files.delete` (corbeille).
- Aperçu : `preview.open` (ouvre un fichier), `preview.follow` (lien cliqué), `preview.close` (arrête la surveillance), `preview.browser` (page HTML dans le navigateur par défaut), `preview.save`.
- Git, lectures : `git.watch` (suit un dépôt, chemin vide pour arrêter), `git.refresh` (relit l'état), `git.init` (crée un dépôt et le suit), `git.history` (portée et nombre de commits), `git.diff` (diff d'un fichier), `git.details` (commit ou stash), `git.conflict` (fichier en conflit pour le résolveur).
- Git, index et copie de travail : `git.stage`, `git.unstage`, `git.discard`, `git.stageLines`, `git.unstageLines`, `git.discardLines`, `git.ignore`, `git.resolve`, `git.resolveText` (résultat du résolveur), `git.takeSide` (version courante, entrante ou suppression).
- Git, historique : `git.commit` (amend et push facultatifs), `git.merge`, `git.rebase`, `git.cherryPick`, `git.revert`, `git.reset`, `git.continue`, `git.abort`, `git.undo`.
- Git, synchronisation : `git.push`, `git.pushBranch` (branche non courante, entière ou jusqu'à un commit), `git.pull`, `git.fetch`.
- Git, références et stash : `git.switch`, `git.branchCreate`, `git.branchRename`, `git.branchDelete`, `git.remoteBranchDelete`, `git.refsDelete` (suppression groupée), `git.tagCreate`, `git.tagDelete`, `git.tagPush`, `git.stash`, `git.stashApply`, `git.stashDrop`.
- MR/PR : `forge.list` (MR/PR du dépôt), `forge.branch` (pastille d'une branche ; `merged` pour les tâches, avec les fusionnées), `forge.form` (formulaire de création ou de modification, cible facultative), `forge.compare` (couple source / cible), `forge.create` (création, push facultatif), `forge.update` (modification ou fermeture).
- Worktrees : `worktrees.sources` (dépôts proposés), `worktrees.plan` (plan sans écriture), `worktrees.list` (worktrees du dépôt d'un dossier), `worktrees.create`, `worktrees.remove`.
- Clonage : `clone.suggest` (texte du presse-papiers à reconnaître), `clone.plan` (plan sans écriture), `clone.start` (clonage).
- Revue : `review.open` (dossier et portée), `review.diff` (fichier entre deux objets du résumé), `review.seen` (fichier vu ou non), `review.comment` (remarque ajoutée, ou modifiée avec `id`), `review.uncomment`, `review.resolve` (résolue ou rouverte), `review.resend` (repasse en brouillon), `review.compose` (message des brouillons), `review.sent` (remarques remises à Claude et arbre envoyé).
- MCP : `mcp.response` (réponse à un `mcp.request`).
- Mises à jour : `update.check` (vérification), `update.install` (téléchargement), `update.cancel` (annule le téléchargement), `update.apply` (installation et redémarrage), `update.history` (historique des notes de version).
- Journal de la barre de statut : `statusLog.append` (ajoute un message), `statusLog.clear` (vide le journal).
- Fenêtres : `terminal.hold` (retient la sortie avant un transfert), `window.transfer` (contenu à déplacer : workspaces, texte et taille des terminaux, disposition ; fenêtre nommée, curseur ou nouvelle fenêtre), `terminal.adopted` (terminaux reçus prêts, ou retenue relâchée après un échec), `window.summary` (onglets d'une fenêtre détachée), `window.workspaces` (workspaces de la fenêtre principale, avec leur note), `window.showMainNote` (affiche la note d'un workspace dans la fenêtre principale, mise au premier plan), `window.dragMove` (pointeur hors de la fenêtre pendant un glisser : nom affiché, onglet seul ou non), `window.dragEnd` (fin de l'aperçu).
- Navigateur : `browser.attach` (crée la vue du pane), `browser.bounds` (rectangle et visibilité), `browser.snapshot` (image affichée à la place de la vue masquée), `browser.navigate`, `browser.back`, `browser.reload` (navigation), `browser.viewport` (bureau ou mobile), `browser.devtools` (outils de développement), `browser.focus` (focus dans la page), `browser.close` (libère la vue), `browser.console`, `browser.network` (journaux filtrés), `browser.screenshot` (capture PNG), `browser.elements` (plan de la page avec références), `browser.click`, `browser.type`, `browser.press`, `browser.scroll`, `browser.evaluate` (actions de Claude Code dans la page).

### Hôte → web

- Application : `app.hello` (état initial, avec `theme` : couleur affichée et préréglages, et `recovery` après une quarantaine), `app.closing` (demande de fermeture avec l'activité des panes), `session.saved`, `session.saveFailed` (résultat d'une écriture), `error` (erreur à afficher, `pane` pour un échec `terminal.*` seulement).
- Statistiques et succès : `achievements.state` (statistiques, succès et succès d'événement, aussi dans `app.hello`), `achievements.unlocked` (succès débloqués à annoncer), `events.unlocked` (succès d'événement débloqués).
- Saison de Noël : `season.state` (saison, événement, jours avant Noël, calendrier, cosmétiques d'événement, cadeau en attente ; aussi `season` dans `app.hello`), `season.doorOpened` (case ouverte, son cosmétique, passage de la case 24), `season.sleigh` (passage du traîneau et son cadeau), `season.giftReceived` (cosmétique acquis).
- Réglages : `settings.result` (réglages et état des intégrations pour l'écran Paramètres), `settings.exported`, `settings.imported` (à confirmer par `settings.save`), `appearance.changed` (taille enregistrée), `appearance.ambiance` (ambiance enregistrée après sa commande), `appearance.mediaImported` (nom du fichier copié), `appearance.theme` (tokens et thème du terminal de la couleur de Tily), `appearance.projectsResolved` (projet, couleur de projet et tenue des compagnons de chaque dossier), `dialog.picked` (chemin choisi).
- Terminaux : `terminal.output` (sortie), `terminal.cwd` (OSC 7), `terminal.exit` (fin du shell), `terminal.pathMissing` (dossier disparu et repli), `terminal.dropped` (chemins mis en forme pour le shell), `terminal.activityResult` (panes actifs, `request` renvoyé, 0 sans numéro).
- Agents : `agent.states` (agent de chaque pane qui en a un), `agent.join` (notification cliquée), `companions.shiny` (compagnons chromatiques rencontrés pour la première fois et total), `mcp.request` (outil appelé par Claude Code, nommé comme l'enum `McpTool` de `mcpMessages.ts`).
- Projets et contexte : `projects.listed`, `projects.repositoriesFound`, `projects.repositoryRemembered`, `context.result`, réponses aux demandes correspondantes.
- Explorateur : `files.listed` (contenu d'un dossier), `files.created`, `files.renamed`, `files.deleted` (confirmations), `files.gitMarks` (marques Git de l'arbre), `files.searched` (fichiers du projet).
- Aperçu : `preview.loaded` (ouverture ou rechargement), `preview.saved`, `preview.saveFailed` (résultat d'un enregistrement), `preview.requested` (page HTML ouverte par Claude Code).
- Git : `git.state` (état du dépôt suivi), `git.changed` (état inchangé, diff à recharger), `git.history`, `git.diff`, `git.details`, `git.conflict` (réponses aux lectures), `git.done`, `git.failed`, `git.pushRejected` (fin d'une opération), `git.autoFetchStarted`, `git.autoFetchEnded` (fetch automatique en cours).
- MR/PR : `forge.listed`, `forge.branchListed`, `forge.formLoaded`, `forge.compared`, `forge.created`, `forge.updated`, réponses aux messages `forge.*`.
- Worktrees : `worktrees.sourcesFound`, `worktrees.planned`, `worktrees.listed` (réponses aux lectures), `worktrees.progress` (étape en cours), `worktrees.created` (dossier prêt, le web ouvre le workspace), `worktrees.done`, `worktrees.failed` (fin d'une opération), `worktrees.purging`, `worktrees.purged` (effacement en arrière-plan).
- Clonage : `clone.suggested` (adresse reconnue, ou rien), `clone.planned` (plan et dossiers parents proposés), `clone.progress` (étape en cours), `clone.done` (dépôt cloné, le web l'ouvre), `clone.failed`.
- Revue : `review.summary` (branche, base, portée, objets comparés, fichiers, remarques et progression), `review.diffLoaded` (diff d'un fichier), `review.composed` (texte, remarques et arbre à confirmer par `review.sent`), `review.changed` (Claude a répondu à une remarque de ce dépôt), `review.failed`.
- Mises à jour : `update.state` (état des mises à jour), `update.restart` (installeur prêt, le web ferme l'application), `update.history` (versions et leurs notes, ou erreur en français).
- Journal de la barre de statut : `statusLog.added`, `statusLog.cleared` (journal modifié).
- Fenêtres : `terminal.held`, `window.transferred` (réponses numérotées), `window.receive` (contenu reçu, point de dépôt ou cible explicite), `window.detached` (onglets des fenêtres détachées, pour la fenêtre principale), `window.mainWorkspaces` (workspaces de la fenêtre principale, pour « Rattacher » et les notes liées), `window.showNote` (note à afficher dans la fenêtre principale), `window.dragOver` (point survolé par un glisser venu d'une autre fenêtre), `window.dragLeave`. `app.hello` porte `window` (rôle, identifiant) et une session nulle pour une fenêtre détachée ; `app.closing` porte `detached`.
- Navigateur : `browser.state` (état d'un pane navigateur), `browser.newPane` (lien à ouvrir dans un nouveau pane), `browser.focused` (la page a pris le focus), `browser.key` (raccourci de Tily tapé dans la page), `browser.failed` (vue impossible à créer), `browser.reply` (réponse à une commande numérotée).

## Construction

- `dotnet build Tily.slnx` construit tout. La cible `BuildWeb` de `Tily.Host.csproj` lance `pnpm install --frozen-lockfile` puis `pnpm build` si `web/dist/index.html` manque ou en Release ; `web/dist` est copié dans `wwwroot/` à la construction et à la publication.
- Publication autonome : `dotnet publish src/Tily.Host/Tily.Host.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained -o publish`. `EnableMsixTooling` est requis pour que le `.pri` soit publié. L'hôte est publié en ReadyToRun (moins de JIT au démarrage), avec un GC de station non concurrent et `System.GC.ConserveMemory` : son tas reste petit, un thread de GC en arrière-plan ne s'y justifie pas. Le `tily-mcp.exe` .NET copié dans le même dossier est ensuite remplacé par sa publication Native AOT (`dotnet publish src/Tily.Mcp/Tily.Mcp.csproj -c Release -r win-x64`, `PublishAot` dans le projet), qui exige les outils C++ de Visual Studio (charge de travail « Développement Desktop en C++ ») ; `tily-mcp.dll`, son `.pdb`, son `.deps.json` et son `.runtimeconfig.json` sont retirés, l'hôte n'en chargeant aucun.
- Installeur : `scripts/build-installer.cmd` publie l'hôte puis `tily-mcp.exe` en Native AOT (dossier de `vswhere.exe` ajouté au `PATH`, dont le `vcvarsall.bat` de Visual Studio 2019 a besoin), télécharge le programme d'installation WebView2 Evergreen et compile `installer/Tily.iss` (Inno Setup 6). Installation par utilisateur sans droits administrateur, WebView2 installé seulement s'il manque. La désinstallation lance `Tily.exe --remove-claude-hooks` et propose de supprimer le dossier de données (non par défaut). L'installeur n'est pas signé : SmartScreen avertit au premier lancement. Mise à jour intégrée : `/WAITPID` fait attendre la fin de Tily, `/RELAUNCH=1` relance `Tily.exe` par l'Explorateur avec les droits de l'utilisateur d'origine.
- Release (branche `main`) : tag `v<version>` et installeur `Tily-<version>-setup.exe` obligatoires : la mise à jour intégrée cherche cet installeur dans la dernière release et affiche les notes de toutes les versions publiées depuis la version installée. Le workflow `.github/workflows/stable.yml` les publie à chaque push sur `main` : version calculée depuis les tags (`scripts/stable-version.sh` : mineure suivante de la dernière version stable, ou version imposée par `workflow_dispatch` pour un correctif), `scripts/build-installer.cmd stable <version>`, notes tirées des commits gitmoji depuis la version stable précédente (`scripts/release-notes.sh`), release « Latest » créée sur le commit poussé.
- Bêta (branche `develop`) : `scripts/build-installer.cmd beta <version>` publie avec `-p:Channel=beta` et produit `TilyBeta-<version>-setup.exe`, publié en pré-release, que Tily stable ignore, par le workflow `.github/workflows/beta.yml` à chaque push sur `develop` : version calculée depuis les tags (`scripts/beta-version.sh`), notes tirées des commits gitmoji depuis la bêta précédente (`scripts/release-notes.sh` : ✨ Nouveautés, ⚡️ et 💄 Améliorations, 🐛, 🚑 et 🔒 Corrections, numéro de la PR de la fonctionnalité en suffixe, même à travers la PR de `develop` vers `main`), pré-release créée sur le commit poussé. Tily Beta s'installe à côté de Tily (AppId, dossier, données, notifications et icône propres) ; hooks et serveur MCP restent partagés, car le hook et `tily-mcp.exe` suivent `TILY_DATA_DIR`.
- Développement : `pnpm dev` dans `web/` et l'hôte lancé avec `TILY_WEB_DEV_URL=http://localhost:5173`. `TILY_DATA_DIR=<chemin absolu>` isole session, texte, réglages, états d'agents et profil WebView2, pour lancer une version de développement à côté d'un Tily installé sans écraser sa session.

## Conventions

- Messages d'erreur en français ; les termes Git restent en anglais et invariables (push, pull, fetch, stash, stage, merge, rebase, amend, checkout, cherry-pick, revert). Suffixe `Model` pour les classes de données, suffixe `Async` pour les méthodes asynchrones, aucun commentaire dans le code, fichiers de moins de 400 lignes.
- Les erreurs attendues du pont remontent en `error` au web ; une exception inattendue ne doit jamais faire tomber l'hôte.
