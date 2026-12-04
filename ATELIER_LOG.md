# Journal de l’atelier (issue #266)

Boucle autonome d’implémentation de la 3.0.0-beta.1 (Montrer, Relire, Confier). Une entrée par itération : ce qui a été fait, comment c’est vérifié, ce qui reste.

## Backlog de la beta.1

Montrer
- [x] Envoyer à Claude : dialogue, sélection ou sortie en échec, destinataires, Insérer / Envoyer
- [x] « Nouveau Claude à côté » : destinataire proposé d’office quand aucun Claude ne tourne
- [x] Fichier ou dossier de l’arbre, lignes choisies du diff Git
- [x] Autres sources : sélection de l’aperçu, commit du graphe (itération 17), résultat de la recherche dans les terminaux (itération 19)
- [x] Blocs de commandes (É6) : marge par statut, état « en cours », actions au survol, « Envoyer l’erreur à Claude », en-tête collant (itérations 20 et 28)
- [x] Erreurs du navigateur : liste depuis le compteur, envoi avec l’adresse (itération 18)
- [x] Pointer un élément de la page (É7, itération 22)
- [x] Capture annotée (É8, itérations 23, 27, 32 et 33 : repères, cadre, flèche, texte, couleur, masque, recadrage, fenêtre et aperçu, captures gardées avec la tâche)

Relire
- [x] Revue de branche (É9), lecture : diff contre la base, portées, fichiers vus, J / K / V
- [x] Revue de branche (É9), remarques : brouillons sur une ligne ou une plage, envoi en un message, « Depuis ma revue »
- [x] Depuis ma dernière revue (É10) : sort des remarques, réponse de Claude par MCP, Résoudre / Rouvrir / Renvoyer
- [x] Tours de l’agent (É11) : instantané par prompt, Annuler / Rétablir, diff du tour (itérations 24 et 25)
- [x] Relecteur Claude (itération 26)

Confier
- [x] Tâche et « Nouvelle tâche » (É2), texte libre, issues GitHub ou GitLab (itération 29), limite d’agents et file (itération 34), modèles (itération 35) ; lots à venir (bêta 2)
- [x] Atelier (É1), groupes par attente, Rejoindre / Relire
- [x] Vue « Tâche » (É3) : statut, brief, branche et MR, actions, feu vert (itération 36), étapes du plan validé (itération 38) ; « Faire de ce workspace une tâche »
- [x] Livrer (É3b) : statuts « En MR » et « Fusionnée », « Ouvrir la MR », « Nettoyer… », CI et « Envoyer le job à Claude » (itération 30), MR pré-remplie depuis la tâche (itération 31)
- [x] Reprise des sessions après redémarrage (itération 15 : « Reprendre Claude » dans tout pane)
- [x] Intégration Claude tenue à jour après chaque mise à jour (itération 16)

## Constats hors périmètre

- Un split fait juste après l’ouverture d’un pane réaffiche, dans le pane d’origine, la ligne de commande encodée du shell (`-EncodedCommand`, base64) par-dessus la sortie : ConPTY la redessine au redimensionnement. « Copier la sortie de la dernière commande » et « Envoyer à Claude » la reprennent alors. Vu sur Windows 10 19045, présent avant la 3.0.

## Itérations

### 1 — Envoyer à Claude

- `web/src/claude/` (contexte, destinataires, actions), `claudeSendStore`, `ClaudeSendDialog`, commande `sendToClaude` (Ctrl + Maj + S, Leader puis S), palette et menu du terminal.
- Vérifié dans une instance isolée : sortie en échec préremplie, sélection préremplie, Envoyer (texte puis Entrée), Insérer (sans Entrée, pane de Claude rejoint), refus vers un Claude en attente, Échap, menu, palette.
- Vérifié avec un vrai Claude Code 2.1.333 : le collage de plusieurs lignes reste dans le prompt (Insérer) ; Envoyer est soumis et Claude répond. Sans `ESC [ I`, l’Entrée est ignorée ; regroupées dans une seule écriture, les séquences de focus sont lues comme du texte. D’où trois écritures espacées de 80 ms.
- Les caractères invisibles d’une sortie de terminal font afficher « Removed N invisible characters » par Claude : les extraits en sont nettoyés.

### 2 — Nouveau Claude à côté, arbre et diff

- Hôte : `PaneAgentModel.Reported` (état venu des hooks), exposé au web. Tests de l’adaptateur et du moniteur mis à jour, deux tests ajoutés.
- Web : destinataire « Nouveau Claude à côté » (`claudeLaunch.ts`), « Envoyer à Claude… » dans le menu de l’arbre, bouton « Claude » dans la barre des lignes choisies du diff (`claudeGitActions.ts`).
- Vérifié dans une instance isolée (itération 2) : pastille du fichier avec son chemin complet, pastille de 3 lignes de diff avec l’en-tête « Modifications non stagées de …\app.txt (lignes 2 à 4) », nouveau Claude proposé d’office. Avec un vrai Claude : dans un dossier non approuvé, rien n’est tapé dans l’écran de confiance pendant 15 s ; dans le dépôt approuvé, le texte arrive dans le prompt une fois la session signalée.

### 3 — Revue de branche, lecture

- Hôte : `Tily.Core/Review` (instantané de la copie de travail par un index temporaire, base, fichiers et diffs entre deux objets, « vu » par blob gardé dans `reviews/`), `ReviewFeed`, `GitRunner.WithEnvironment`. 14 tests.
- Web : `review/reviewActions.ts`, `reviewStore`, `ReviewView` (en-tête, portées, progression, liste des fichiers, diff par `GitDiffView`), commande `reviewBranch` (Ctrl + Maj + R, Leader puis R), palette.
- Vérifié dans une instance isolée sur un dépôt de test : branche → develop, 3 fichiers (commit de branche, modification, non suivi), 0/3 vus · 5 lignes restantes, V coche et passe au suivant, J / K, portée « Non commité », Échap ferme et rend le focus au pane, « vu » perdu quand le fichier change.

### 4 — Remarques de revue

- Hôte : remarques dans l’état de revue (`ReviewComments` : validation, ancre, message), `review.comment`, `review.uncomment`, `review.compose`, `review.sent` ; 9 tests.
- Web : `ReviewDiffView` (gouttière des remarques, choix d’une ligne ou d’une plage), `ReviewRemarks` (brouillon, liste, envoi), `reviewCommentActions.ts` ; la pastille `Revue · N remarques` passe par « Envoyer à Claude » et confirme `review.sent` une fois remise.
- Vérifié dans une instance isolée avec un faux Claude dans un split : remarque sur une ligne puis sur une plage, marque dans la gouttière, modification (curseur en fin de texte), suppression, remarque sur un fichier ajouté, envoi d’un message de 2 remarques numérotées avec les lignes citées, revue gardée et focalisée, remarques « Envoyée », « Depuis ma revue » limité au fichier modifié ensuite, remarques retrouvées à la réouverture.

### 5 — Suivi des remarques et réponses de Claude

- Hôte : sort calculé (traitée, intacte, ligne modifiée) et remarques qui suivent leurs lignes (`ReviewComments.Follow`), Résoudre / Rouvrir / Renvoyer, outils MCP `tily_review_remarks` et `tily_review_reply` traités dans l’hôte (`McpReviewTools`, avant le relais à l’interface), `review.changed` diffusé. 9 tests (`ReviewFollowUpTests`).
- Web : `ReviewRemarkCard` (statut, réponse de Claude, actions), relecture à `review.changed`.
- Vérifié dans une instance isolée, par le vrai `tily-mcp.exe` du build : outils déclarés, trois remarques envoyées « Intacte », lues par l’agent avec leurs lignes, réponse affichée aussitôt « Traitée par Claude » sans relire, après une ligne ajoutée au-dessus et une ligne modifiée : remarques déplacées (2→3, 5→6) et « Ligne modifiée, sans réponse », Résoudre / Rouvrir / Renvoyer, identifiant inconnu refusé en français.

### 6 — Tâches et Atelier

- Hôte : `TaskModel` dans le workspace de la session, validé (`SessionValidator`) ; 2 tests. Commandes `atelier` (Ctrl + Maj + Q, Leader puis Q) et `newTask` (Ctrl + Maj + N, Leader puis D).
- Web : `model/tasks.ts` (statut tiré de l’état de Claude, groupes, branche du titre), `task/taskActions.ts` (dialogue, plan, worktree, workspace de la tâche, brief remis quand Claude est prêt), `atelierActions.ts`, `NewTaskDialog`, `AtelierView`.
- Vérifié dans une instance isolée avec un faux `claude.cmd` en tête du PATH (il note ses arguments et ce qu’il reçoit, et signale sa session comme le hook) : branche calculée, worktree créé dans le dossier des worktrees réglé, Claude lancé avec `--permission-mode plan` dans le worktree, brief « Tâche : … » remis puis Entrée, Atelier « En cours » puis « À relire » avec le message de Claude, R ouvre la revue de la branche de la tâche contre develop.

### 7 — Vue « Tâche »

- Hôte : vue `task` acceptée par la session, commande `toggleTask` (Leader puis K).
- Web : `TaskPanel` dans le panneau de droite (icône ✓), libellés de statut partagés avec l’Atelier, `adoptWorkspaceAsTask`.
- Vérifié dans une instance isolée avec le faux `claude.cmd` : titre, « En cours », « plan d’abord », branche, brief ; « Message à Claude… » choisit le Claude de la tâche ; « Relire la branche » ouvre la revue contre develop ; un autre workspace affiche « n’est pas une tâche » puis devient une tâche sur `main`.

### 8 — Livrer : MR et nettoyage

- Hôte : `ForgeService.ForBranch(…, withMerged)` (GitHub `--state all`, GitLab `state=all`, fermées écartées, cache à part), `forge.branch` avec `merged` ; 3 tests.
- Web : statuts « En MR » et « Fusionnée », groupes « En MR » et « À nettoyer » de l’Atelier, « Ouvrir la MR » et « Nettoyer… » (Atelier et vue Tâche), `taskBranchKey`.
- Vérifié dans une instance isolée sur un dépôt de test dont `origin` pointe sur le dépôt GitHub de Tily, branche `feat/workspace-filter` (PR #264 fusionnée, lue par le vrai `gh`, sans rien écrire) : vue Tâche « Fusionnée » avec « Nettoyer… » et « Ouvrir #264 », Atelier « À nettoyer », dialogue de suppression du worktree, worktree et branche supprimés. Le statut « En MR » n’a pas pu être vérifié : aucune PR ouverte sur le dépôt.

## Atelier des missions (cap fixé le 1/12/2026)

Conception : `.claude/plans/tily-3.0-atelier-missions.html`. L’Atelier devient aussi un écran à part pour lancer une équipe d’agents sur n’importe quelle mission (recherche, outil, code, récurrente), avec un Claude chef d’orchestre.

Réponses de l’utilisateur :
- dossier des missions : `Documents\Atelier` par défaut, réglable dans les Paramètres ;
- autonomie par défaut : tout, commandes comprises (`--permission-mode bypassPermissions`) ;
- aucun plafond de coût par défaut ;
- un terminal par agent, toujours visible : chaque agent, chef compris, est un Claude Code interactif dans son terminal (pas de `claude -p` en arrière-plan) ;
- garder les deux : la vue Atelier par-dessus les terminaux (tâches) reste, l’écran Atelier s’ajoute ;
- commencer par les étapes 1 (écran, mission, chef) et 2 (agents).

Architecture retenue :
- Une mission est un workspace de la session marqué `mission` (titre, objectif, type, dossier, autonomie, date), masqué du panneau des workspaces et affiché dans l’écran Atelier. Son onglet porte les panes des agents (chef d’abord) en grille ; chaque pane d’agent porte son nom (`pane.label`).
- Les terminaux d’une mission démarrent sans être affichés (`terminalRegistry.startDetached` : xterm créé hors du DOM avec une taille par défaut, `terminal.create` aussitôt, `open` au premier affichage) : le chef peut lancer des agents dans une mission qu’on ne regarde pas.
- Dossier `<Atelier>\<slug>\` : `MISSION.md` et `journal.md` écrits par l’hôte, `agents\<nom>\` (dossier de travail de chaque agent, dont le terminal s’ouvre dans le dossier de la mission ; voir l’itération 10), `résultats\`. Réglage `atelierFolder` dans `projects.json`.
- Le chef et les agents sont lancés par `claude --permission-mode <autonomie>` ; leur consigne (objectif et règles d’orchestration pour le chef, consigne pour un agent) est collée et envoyée quand leur session est signalée (`awaitReadyClaude`), donc après l’écran de confiance ou d’acceptation éventuel.
- Outils MCP de l’Atelier pour le chef, calculés côté interface (`mcp/mcpAtelier.ts`) : `tily_mission`, `tily_agent_start`, `tily_agents`, `tily_agent_message`, `tily_agent_wait`, `tily_agent_stop`, `tily_mission_done`.
- Écran Atelier : bascule « Terminaux | Atelier » dans l’en-tête ; missions à gauche (rangées comme l’Atelier), mission au centre (en-tête, grille des terminaux d’agents), résultats à droite (arbre du dossier `résultats` avec l’aperçu de Tily).

Backlog des missions :
- [x] 9 — Modèle de mission (session, validation), dossier de mission, réglage du dossier, écran Atelier, « Nouvelle mission », chef lancé avec sa consigne, dossier affiché
- [x] 10 — Agents : `startDetached`, `pane.label`, outils MCP du chef, grille des agents, questions d’agent dans « Vous attendent »
- [x] 11 — Arrêt et reprise d’une mission ; missions dans la vue Atelier par-dessus les terminaux ; journal
- [x] 13 — Avertissement quand le serveur MCP est désactivé
- [x] 14 — Livrable attendu selon le type de mission
- [x] 12 — Récurrence (relance programmée, rattrapage, nouveautés)

### 9 — Écran Atelier et missions

- Hôte : `Tily.Core/Atelier` (`MissionFolders` : dossier, MISSION.md, journal, agents, consignes du chef et d’un agent, commande selon l’autonomie), `AtelierFeed`, réglage `atelierFolder` (projects.json, export, Paramètres), `MissionModel` et `pane.label` dans la session ; 10 tests.
- Web : `atelier/missionActions.ts`, `atelierStore`, `AtelierScreen`, `AtelierSwitch` (en-tête), `NewMissionDialog`, `model/missions.ts`, `terminalRegistry.startDetached`, nom d’agent dans l’en-tête du pane, commandes `atelierScreen` (Leader puis I) et `newMission` (Leader puis Y).
- Vérifié dans une instance isolée avec le faux `claude.cmd` : écran vide, mission créée (dossier `offres-d-emploi-monde` avec MISSION.md, journal, agents, résultats), en-tête, pane « Chef d’orchestre », chef lancé avec `--permission-mode bypassPermissions` dans le dossier, consigne remise, dossier affiché à droite, mission absente du panneau des workspaces, retrouvée en revenant.
- Vérifié avec un vrai Claude Code : `bypassPermissions` affiche un avertissement à accepter tant qu’il ne l’a pas été ; aucun état de hook n’est écrit pendant ce temps, donc rien n’est collé dedans.

### 10 — Agents et outils MCP du chef d’orchestre

- Outils `tily_mission`, `tily_agent_start`, `tily_agents`, `tily_agent_message`, `tily_agent_wait`, `tily_agent_stop`, `tily_mission_done` (`Tily.Mcp/TilyAtelierTools.cs`, `McpAtelier`, `web/src/mcp/mcpAtelier.ts`), grille des agents (`missionTree`), fin de mission dans la session (`doneAtUtc`, `summary`), rejoindre un agent de mission ouvre l’écran Atelier.
- Agents lancés dans le dossier de la mission : la confiance de Claude Code accordée au chef les couvre, pas de question par agent.
- Corrigé en route : `terminal.paste` sur un terminal jamais ouvert envoie le texte puis lève une exception (`textarea` absent) ; l’Entrée ne partait pas et l’agent restait « starting ». Collage par `terminal.input` entre marqueurs, remise protégée.
- Corrigé en route : Leader puis Maj+Q se confondait avec Leader puis Q (règles des raccourcis) ; écran Atelier = Leader puis I, nouvelle mission = Leader puis Y. 24 tests en échec poussés par erreur dans 9d82333, corrigés dans 7ddfaba.
- Vérifié dans une instance isolée (faux `claude.cmd`, client stdio sur le `tily-mcp.exe` de dev, 20 contrôles) : outils déclarés, mission lue, deux agents lancés (écran affiché puis masqué), nom en double refusé, consignes remises, lancement dans le dossier de la mission, grille nommée, attente (agents juste lancés au travail, retour dès qu’Europe a fini avec son résumé), message, question lue, rejoindre ouvre l’écran Atelier, arrêt et journal, le chef ne s’arrête pas, fin affichée et journalisée, refus hors mission, `~/.claude.json` intact.

### 11 — Arrêt, reprise et fermeture des missions

- « Arrêter » (deux Ctrl + C par Claude), « Reprendre » (commande de reprise par `atelier.resume`, `--resume` avec la session retenue dans `pane.claudeSession`, consigne de reprise au chef), « Journal » (aperçu, désormais monté dans l’écran Atelier), « Fermer… » (dossier gardé, journal), missions dans la vue d’ensemble. L’hôte envoie l’identifiant de session des agents ; la session ne le garde que sous forme de GUID.
- Vérifié dans une instance isolée (faux `claude` qui annonce un transcript, reprend `--resume` et quitte sur deux Ctrl + C, 12 contrôles) : Arrêter affiché, session du chef enregistrée, après redémarrage de Tily mission « à l’arrêt » et Reprendre, chef relancé avec `--resume <session>`, consigne de reprise remise, arrêt, journal, aperçu du journal, missions dans la vue d’ensemble et « Ouvrir », fermeture avec dossier gardé.
- Constaté avec un vrai Claude Code : le dossier d’une nouvelle mission déclenche « Quick safety check » de Claude Code, avec « No, exit » présélectionné ; sans réponse « Yes », le chef ne démarre pas. À traiter.

### 11 b — Dossier de l’Atelier approuvé par Claude Code

- Sources officielles (code.claude.com/docs, permissions et security) : hors dépôt Git, l’approbation d’un dossier couvre ses sous-dossiers ; aucune option ne saute le dialogue en mode interactif ; approuver à la main = `projects["<dossier>"].hasTrustDialogAccepted` dans `~/.claude.json` ; le dossier personnel n’est jamais enregistré.
- `ClaudeFolderTrust` (5 tests), `atelier.root` rend l’approbation, `atelier.trust` approuve le seul dossier de l’Atelier réglé ; case « Approuver le dossier de l’Atelier dans Claude Code » dans « Nouvelle mission », cochée par défaut, affichée seulement tant qu’il n’est pas approuvé.
- Vérifié avec de vrais Claude Code (haiku, `tily-mcp.exe` de dev par `--mcp-config --strict-mcp-config`, autonomie « modifications ») : aucune question de confiance ; en 45 s le chef a lancé « Mer » et « Montagne », les a attendus (`tily_agent_wait`), a assemblé `résultats/haikus.md`, coché `plan.md` et terminé la mission avec un résumé affiché sous le titre. Le premier essai, sans approbation, s’était arrêté sur « No, exit ».

### 11 c — Arrêt et reprise éprouvés avec un vrai Claude Code

- Essai réel (haiku, instance isolée) : l’identifiant de session n’était pas retenu, car le script de hook installé (`C:\Program Files\Tily\hooks`, antérieur) n’écrit pas le transcript dans l’état ; Tily lit désormais aussi `sessionId` dans le registre des sessions de Claude Code.
- Deux Ctrl + C ne suffisaient pas toujours (le premier interrompt un tour en cours) : Ctrl + C toutes les 300 ms tant que Claude tourne, six fois au plus.
- `--resume` sur une conversation jamais enregistrée (arrêt avant la première réponse) répond « No conversation found » et rend la main : l’hôte ne met `--resume` que si le transcript existe (`ClaudeConversations`) et donne sinon au chef sa consigne complète (`RestartPrompt`).
- Un `claude.cmd` laisse « Terminate batch job (Y/N)? » après Ctrl + C : la reprise envoie d’abord un Ctrl + C qui le referme (ou vide la ligne de PowerShell).
- Vérifié : chef arrêté en 4 s, relancé avec `claude --resume <session>`, son échange d’avant affiché au-dessus de la consigne de reprise (Ctx 50,6 k), puis il a déposé `résultats/reponse.md` et terminé la mission.

### 12 — Missions récurrentes

- Hôte : `MissionSchedule` (chaque heure, chaque jour à HH:MM, chaque semaine tel jour à HH:MM ; 10 tests), `MissionModel.Recurrence` et `LastRunUtc` (récurrence mal formée retirée à la validation), `RunPrompt`, `atelier.rerun`, échéancier d’une minute dans la fenêtre principale sur la dernière session enregistrée (`atelier.due`, une fois par échéance).
- Web : `missionRuns.ts` (`runMissionAgain`, `changeRecurrence`), `launchInPane` partagé avec la reprise, champs `MissionRecurrenceFields` dans « Nouvelle mission » et dans l’éditeur `MissionScheduleEditor` (puce de récurrence de l’en-tête), « Nouvelle exécution » à l’arrêt.
- Vérifié dans une instance isolée (faux `claude`, 9 contrôles) : « Une fois » par défaut, puce « chaque jour à 08:00 », exécution manquée pendant que Tily était fermé rattrapée au redémarrage (chef neuf sans `--resume`, consigne d’exécution remise, agent précédent fermé, `lastRunUtc` enregistré, journal), planification changée en « chaque mercredi à 00:00 », nouvelle exécution à la main après « Arrêter ».

### 13 — Avertissement du serveur MCP dans « Nouvelle mission »

- Sans le serveur MCP de Tily, le chef n’a pas les outils de l’Atelier et travaille seul : « Nouvelle mission » le dit, avec « Activer » quand c’est possible ; le dialogue redemande les réglages à son ouverture.
- Vérifié dans une instance isolée : pas d’avertissement avec le serveur activé ; message `settings.result` capturé puis rejoué avec `installed: false` par `chrome.webview.dispatchEvent` : avertissement et « Activer » affichés, sans toucher à `~/.claude.json`.

### 14 — Consigne du chef selon le type de mission

- « Livrable attendu » dans la consigne du chef : rapport sourcé et données réutilisables pour une recherche ; outil qui marche, avec README et vérification, pour un outil. Le type suit aussi la reprise sans conversation et la nouvelle exécution (`Scope`). 2 tests.
- Vérifié dans une instance isolée (faux `claude`, case d’approbation décochée) : mission « Convertisseur » de type outil, consigne avec le livrable et `README.md`, en-tête « outil », `~/.claude.json` inchangé.

### 15 — « Reprendre Claude » dans tout pane après un redémarrage

- Point « Reprise des sessions après redémarrage » de la beta.1, étendu à tous les panes : la conversation de Claude est retenue par pane (`claude/claudeSessions.ts`), oubliée quand Claude se ferme pendant que Tily tourne (sauf mission) ; après un redémarrage, l’en-tête du pane propose « Reprendre Claude » (`claude --resume`, vérifié par l’hôte : `atelier.claudeResume`) ou « × ».
- `ClaudeHome` : Tily lit les fichiers de Claude Code dans `CLAUDE_CONFIG_DIR` s’il est défini ; les tests s’en servent pour ne plus écrire dans le vrai `~/.claude.json` (le test de l’itération 11, lancé deux fois sans isolation, y avait ajouté l’approbation de `atelier-it11`).
- Corrigé en route : un Ctrl + C envoyé avant la commande pendant que PowerShell chargeait son profil le fermait (code 0xC000013A) ; `launchInPane` ne l’envoie plus que si une commande tourne encore.
- Vérifié dans une instance isolée (faux `claude`, `CLAUDE_CONFIG_DIR` jetable, 6 contrôles) : conversation retenue, pas de bouton pendant que Claude tourne, bouton après redémarrage, relance par `claude --resume <id>`, bouton masqué ensuite, conversation oubliée quand Claude se ferme normalement. Tests des itérations 11 et 12 rejoués : 12 et 9 contrôles verts, aucune entrée ajoutée à `~/.claude.json`.

### 16 — Intégration Claude tenue à jour

- Constat : les hooks déclarés chez l’utilisateur (version installée) n’ont ni `SubagentStart`, ni `SubagentStop`, ni le filtre `if` du groupe `Bash` ; rien ne les complétait après une mise à jour.
- `ClaudeHooksInstaller.RefreshIfOutdated` au démarrage (après `RepointIfMissing`) : hooks Tily présents mais périmés complétés avec le script qu’ils utilisent déjà (une copie de développement ne détourne pas les hooks de la version installée) ; fichier suivant `CLAUDE_CONFIG_DIR`. 3 tests.
- Vérifié dans une instance isolée (`CLAUDE_CONFIG_DIR` jetable, `settings.json` à 4 événements pointant un script « installé ») : 11 événements après démarrage, même script, autres réglages gardés, vrai `~/.claude/settings.json` intact.
- Conséquence : lancer la build de développement sans `CLAUDE_CONFIG_DIR` complète les hooks réels de l’utilisateur, avec son script installé.

### 17 — Envoyer à Claude depuis l’aperçu et le graphe

- Nouvelles pastilles `FileExtract` (sélection de l’aperçu d’un fichier, sinon le fichier) et `Commit` (menu d’un commit du graphe : SHA, auteur, message, dépôt, `git show` suggéré). Reste de ce point du backlog : un résultat de la recherche dans les terminaux.
- Vérifié dans une instance isolée (dépôt jetable, 4 contrôles) : sélection d’une ligne de l’aperçu envoyée comme « Extrait de notes.txt · 1 ligne » avec le chemin complet en en-tête, aperçu sans sélection envoyé comme fichier, commit « Ajouter les notes » envoyé avec son SHA complet, son auteur et son dépôt.
- Constat du test : un clic sur « Graphe » juste après Ctrl + Maj + G n’a pas ouvert le graphe (trois essais), la palette si ; non élucidé, peut-être un effet du test (clic avant la fin du chargement).

### 18 — Erreurs du navigateur listées et envoyées à Claude

- Le compteur d’erreurs d’un pane navigateur ouvre « Erreurs depuis le dernier chargement » (`BrowserErrorsPanel`, `browser/browserErrors.ts`) : erreurs de console et requêtes en erreur du chargement courant, « Envoyer à Claude… » (pastille `BrowserErrors` avec l’adresse de la page) et « Outils de développement ». Le panneau recouvre la page : le calque des navigateurs affiche alors sa capture.
- Vérifié dans une instance isolée (serveur local : `console.error` et `fetch` d’une adresse absente, 5 contrôles) : compteur à 3 (console, `absent.json` et `favicon.ico` en 404), liste complète, pastille « Erreurs de la page · 3 » avec l’adresse en en-tête, panneau refermé après l’envoi.

### 19 — Envoyer à Claude une ligne trouvée dans les terminaux

- « Rechercher dans tous les terminaux » : Ctrl + Entrée, ou le bouton « Claude » de la ligne choisie, envoie la ligne avec 5 lignes avant et 10 après, depuis son pane (pastille `TerminalLine`). Clôt le point « Autres sources » du backlog.
- Vérifié dans une instance isolée (4 contrôles) : bouton sur le résultat choisi, pastille « Ligne trouvée · … » avec le terminal en en-tête, recherche refermée, Ctrl + Entrée équivalent.

### 20 — Blocs de commandes (É6, premier pas)

- Au bout de la ligne de chaque commande PowerShell terminée : point vert ou rouge (durée en infobulle), actions au survol (Copier, Sortie, Relancer, Claude), pastille « ✗ En échec après … · Envoyer l’erreur à Claude » sur la seule dernière commande en échec (`terminal/commandBlocks.ts`, `commandRow`, `sendFinishedCommandToClaude`).
- Reste de l’É6 : en-tête collant de la commande dont on lit la sortie, état « en cours », choix des erreurs à envoyer depuis la liste d’un pane navigateur.
- Corrigé en route : une décoration `anchor: 'right'` d’une cellule se plaçait à gauche (point sur le « P » du prompt, pastille hors de l’écran) ; décoration de toute la largeur, transparente aux clics, contenu calé à droite.
- Vérifié dans une instance isolée (5 contrôles et capture) : réussie puis en échec avec pastille, texte de la pastille, pastille ouvrant « Envoyer à Claude » avec la sortie de `Get-Item`, quatre actions, « Relancer » qui rejoue la commande et retire la pastille.

### 21 — Commande en cours et choix des erreurs du navigateur

- Blocs de commandes : point gris pulsant sur la commande qui tourne (`onCommandStarted` dans `commandOutput.ts`), remplacé par le point de résultat à la fin.
- Erreurs d’un pane navigateur : une case par erreur, cochée d’office ; « Envoyer à Claude (n) » n’envoie que les erreurs cochées.
- Vérifié dans une instance isolée : `Start-Sleep -Seconds 3` montre le point « en cours » puis un seul bloc à la fin, blocs suivants inchangés (7 contrôles) ; favicon décochée, « Envoyer à Claude (2) », pastille « Erreurs de la page · 2 » (6 contrôles).

### 22 — Pointer un élément de la page (É7)

- Bouton « Pointer un élément » des panes navigateur : script injecté (`BrowserPointer`) qui surligne l’élément survolé, avale le clic et rend sa description par `chrome.webview.postMessage`, acceptée par l’hôte seulement pendant un pointage lancé par lui ; « Envoyer à Claude » s’ouvre avec l’élément (pastille `Element`). Échap annule.
- Écarté en route : `Overlay.setInspectMode` du protocole DevTools démarrait sans erreur, mais ni un clic synthétique d’une autre session ni celui de `tily_browser_click` ne le déclenchaient (il attend un vrai survol) ; simuler la souris au niveau système est exclu.
- Vérifié dans une instance isolée (page locale, clic synthétique dans la page par le protocole DevTools, 5 contrôles) : pointage actif, élément `button#suivant` 120×40 avec texte et HTML, « Envoyer à Claude » ouvert avec l’adresse, pointage terminé.

### 23 — Capture annotée (É8, premier pas)

- Bouton « Capturer et annoter » des panes terminal et navigateur, commande de palette : éditeur « Capture annotée » avec repères numérotés et leurs notes, cadres, masques, annulation ; « Copier l’image » ; « Envoyer à Claude… » enregistre le PNG (`CaptureFeed`, `<données>\captures`) et ouvre « Envoyer à Claude » avec la pastille `Capture` (chemin de l’image, notes numérotées).
- Reste de l’É8 : flèches, texte, couleur, capture d’une zone de Tily ou de l’aperçu, captures gardées avec la tâche.
- Vérifié dans une instance isolée (6 contrôles et capture) : capture du terminal à la taille du pane, repère 1 et sa note, masque tracé à la souris, PNG enregistré, pastille « Capture · 1 repère » avec le chemin, capture d’un pane navigateur.

### 24 — Tours de l’agent (É11)

- `Tily.Core/Turns` (`TurnRecorder`, 5 tests), `TurnsFeed`, `task/agentTurns.ts`, `TaskTurns` dans la vue Tâche : un tour par prompt dans un workspace de tâche (instantanés de la copie de travail au début et à la fin), résumé, fichiers et lignes, « Annuler ce tour… » avec « Prévenir Claude », « Rétablir ».
- Reste : « Diff du tour » (la revue limitée au tour) et la portée « Tour » de la revue.
- Vérifié dans une instance isolée (dépôt jetable, faux `claude`, états simulés, 4 contrôles et capture) : tour 1 avec « Pagination faite. », +3 −1 et 2 fichiers ; annulation qui remet `app.ts` et supprime `nouveau.ts` ; Claude prévenu ; rétablissement.

### 25 — Diff du tour (É11)

- Portée `Turn` de la revue (`ReviewTurnRangeModel`, 2 tests), « Diff du tour » dans chaque tour de la vue Tâche, quatrième portée « Tour n » dans l’en-tête de la revue (« main · tour 1 »).
- Vérifié dans une instance isolée (6 contrôles et capture) : la revue du tour ne montre que `app.ts` et `nouveau.ts`, pas un fichier modifié après le tour ; « Toute la branche » le montre ; annuler, prévenir et rétablir fonctionnent toujours.

### 26 — Relecteur Claude

- Statut `suggested` des remarques, `ReviewAgentRemarks.Suggest`, outil MCP `tily_review_suggest`, `ReviewReviewer` (commande limitée à la lecture et consigne avec la portée et `.tily/relecteur.md`), `review.reviewer`, `reviewerActions.ts`, bouton « Faire relire par Claude » dans l’en-tête de la revue, compteur « Relecteur : n suggestions », cartes « Suggestion · Claude relecteur » avec « Écarter » et « Garder » ; 4 tests.
- Vérifié dans une instance isolée (faux `claude`, vrai `tily-mcp.exe` de dev, 11 contrôles et capture) : onglet « Relecteur » ouvert sans prendre le focus, revue toujours affichée, outils permis, consigne avec la portée et les consignes du projet, deux suggestions affichées et comptées, fichier absent refusé en français, Garder en brouillon, Écarter, envoi possible.
- Premier passage du test en échec : palette sollicitée trop tôt après le démarrage de l’instance ; second passage vert sans changement.
- Pas vérifié avec le vrai Claude Code : que `--allowedTools` laisse bien passer `mcp__tily__tily_review_suggest` sans dialogue.

### 27 — Capture annotée : flèche, texte, couleur (É8)

- Outils « Flèche » (glisser) et « Texte » (clic, champ sur l’image, Entrée pose, Échap abandonne), palette de quatre couleurs pour cadre, flèche et texte ; rendu SVG (`CaptureShapeView`) et canvas (`drawShapes`) de la même géométrie.
- Reste de l’É8 : capture d’une zone de Tily ou de l’aperçu, captures gardées avec la tâche.
- Vérifié dans une instance isolée (7 contrôles et capture) : flèche bleue, texte posé en bleu, Échap qui abandonne le texte sans fermer l’éditeur, cadre jaune, Ctrl + Z, PNG enregistré où la flèche et le texte sont bien dessinés (pixels de la couleur choisie dans l’image envoyée).

### 28 — En-tête collant des commandes (É6)

- `commandSticky.ts` et `commandAtTop` : en remontant dans un terminal, l’en-tête donne la commande dont on lit la sortie, son état et sa durée ; clic pour remonter à sa ligne, ↑ ↓ pour passer d’une commande à l’autre. L’état « en cours » existait déjà (point pulsé de l’itération 20) et se retrouve dans l’en-tête.
- Choix : rien quand on suit la sortie en bas du terminal, pour ne pas masquer la première ligne d’un Claude ou d’une commande en direct.
- L’É6 est complet : le choix des erreurs à envoyer depuis la liste d’un pane navigateur existe depuis l’itération 21 (cases à cocher).
- Vérifié dans une instance isolée (7 contrôles et capture) : pas d’en-tête en bas ; ✗ et « en échec après » sur la sortie d’une commande en échec ; ↑ vers la commande réussie précédente, qui reste en tête pendant qu’on lit sa sortie ; ↓ puis ↓ jusqu’en bas où il disparaît ; « en cours » pendant une commande lente.

### 29 — Nouvelle tâche depuis une issue (É2)

- `ForgeIssues` (gh et glab, lecture seule), `ForgeService.Issues`, `forge.issues`, `TaskIssuePicker` (bascule « Texte / Issue », recherche, « assignées à moi », étiquettes), `pickTaskIssue` et `branchOfIssue`, entrée de palette « Nouvelle tâche depuis une issue… » ; 4 tests.
- Vérifié dans une instance isolée avec un faux `gh.exe` en tête du PATH (aucun appel à GitHub ; 6 contrôles et capture) : issues assignées de « equipe/rachel », appel `gh issue list … --assignee @me`, recherche, toutes les issues ouvertes, issue choisie qui remplit titre, brief avec lien et `feat/142-pagination-…`, retour au mode Texte en gardant les champs.
- Reste de l’É2 : modèles d’équipe (avec la configuration d’équipe, É15), lots et « Démarrer après », file d’attente quand la limite d’agents est atteinte.

### 30 — CI de la tâche (É3b)

- `ForgeChecks` (gh et glab, lecture seule), `forge.checks` et `forge.checkLog`, `askForge`, `TaskChecks` dans la vue Tâche, pastille `CiJob` « Envoyer le job à Claude » ; 5 tests.
- Vérifié dans une instance isolée avec un faux `gh.exe` et un faux `claude` (6 contrôles et capture) : CI de #58 avec e2e en échec en tête, vercel en cours, build réussi ; `gh pr checks 58` ; le Claude de la tâche reçoit le lien du job et la fin de son journal lue par `gh run view --job 102 --log-failed` ; aucune écriture vers GitHub.
- Incident de test : un premier passage sans le dossier du faux `claude` dans le PATH a lancé le vrai Claude Code dans l’instance isolée (`CLAUDE_CONFIG_DIR` jetable, instance arrêtée avec ses processus, dossier supprimé).
- Reste de l’É3b : description de la MR pré-remplie depuis la tâche, approbations et discussions, fusion automatique.

### 31 — MR pré-remplie depuis la tâche (É3b)

- « Créer la MR » de la vue Tâche ouvre le formulaire avec le titre de la tâche et une description faite du brief, de « Fait avec Claude » (tours terminés et non annulés) et de « Closes #n » pour une tâche née d’une issue (numéro gardé dans `TaskModel.Issue`). Le chargement du formulaire respecte désormais un titre ou une description déjà renseignés.
- Vérifié dans une instance isolée (faux `gh.exe` sans PR, faux `claude`, 2 contrôles et capture) : titre « Général » et « - Tour 1 : Pagination serveur de 50 en place. (app.ts, nouveau.ts) » toujours là après le chargement ; aucune PR créée.
- Pas vérifié dans l’application : « Closes #n », la tâche adoptée du test n’ayant pas d’issue. Le numéro d’issue de la session est couvert par `SessionValidatorTests` (positif gardé, sinon retiré).
- Reste de l’É3b : rédaction de la description par Claude, reviewers par défaut de l’équipe (É15), approbations et discussions, fusion automatique.

### 32 — Capture de la fenêtre et de l’aperçu, recadrage (É8)

- « Capturer et annoter la fenêtre de Tily… » (palette), bouton de capture de l’aperçu d’un fichier, outil « Recadrer » avec annulation par Ctrl + Z (pile d’annulation commune aux formes et aux recadrages).
- Défaut trouvé et corrigé : un second glisser sur la surface (cadre, flèche, masque, recadrage) était annulé par le navigateur (`pointercancel`), qui démarrait un glisser-déposer natif de la sélection laissée par le premier ; la surface empêche désormais la sélection à l’appui.
- Vérifié dans une instance isolée (6 contrôles, captures) : fenêtre entière (1920×1017), recadrage à 768×508 avec le repère déplacé, Ctrl + Z, PNG envoyé aux dimensions du recadrage, capture de l’aperçu de `notes.txt` aux dimensions de son contenu ; test de l’itération 27 toujours vert.
- Reste de l’É8 : captures gardées avec la tâche.

### 33 — Captures gardées avec la tâche (É8)

- `CaptureFiles` (lecture par nom seulement), `capture.read`, `TaskModel.Captures` (20 au plus, noms validés), `keepCaptureWithTask`, `TaskCaptures` dans la vue Tâche (vignette, source, heure ; clic pour rouvrir, ✕ pour retirer) ; 7 tests.
- Vérifié dans une instance isolée (5 contrôles et capture) : pas de section avant la première capture ; capture envoyée gardée avec sa vignette ; enregistrée dans `session.json` ; rouverte dans l’éditeur aux dimensions du PNG ; retirée de la tâche sans supprimer le fichier.
- L’É8 est complet.

### 34 — Limite d’agents et file des tâches (É2)

- Réglage « Agents au travail en même temps » (`MaxAgents`, `AgentLimit`), file dans la session (`TaskQueue`), `taskQueue.ts` (compte, mise en file, départ automatique sans focus), pied du dialogue « Agents au travail : n/max », « Ajouter à la file » (Ctrl + Maj + Entrée), section « En file » de l’Atelier ; 7 tests.
- Défauts trouvés et corrigés : l’interface ne demandait pas les réglages au démarrage (la limite valait toujours 3), et un brief remis à un terminal jamais affiché passait par `terminal.paste`, qui échoue sans zone de saisie (`typeToClaude` désormais).
- Vérifié dans une instance isolée avec une limite à 1 (7 contrôles et capture) : 0/1 puis 1/1 annoncés, Beta mise en file, file visible dans l’Atelier, Beta démarre seule quand Alpha finit et reçoit son brief en arrière-plan, file vidée, écran resté sur Alpha.

### 35 — Modèles de tâche (É2)

- `TaskTemplates` (fichiers `.tily/modeles/*.md` du dépôt et trois modèles de Tily), `atelier.templates`, mode « Modèle » de « Nouvelle tâche » (`TaskTemplatePicker`), source du brouillon (`TaskSource`) à la place de `fromIssue` ; 5 tests.
- Vérifié dans une instance isolée (4 contrôles et capture) : modèle du projet puis ceux de Tily, « Migration de base » qui remplit titre, brief, branche et « Plan d’abord », « Corriger une erreur » qui le remplace, retour au mode Texte ; test des issues (itération 29) toujours vert.
- Reste de l’É2 : lots et « Démarrer après » (bêta 2).
- Un passage de `dotnet test` a échoué sur un test, puis deux passages complets sont verts : échec intermittent, comme ceux déjà vus avec les verrous de fichiers de `GitSandbox`.

### 36 — Feu vert de la vue Tâche (É3)

- `ReviewService.Status` et `review.status`, `model/greenLight.ts`, `useChecksStore`, `TaskGreenLight` en tête de la vue Tâche : revue, MR, CI et approbation, avec la ligne « Prête à fusionner » ou « Pas encore : … » ; 1 test.
- Vérifié dans une instance isolée (faux `gh.exe` avec une PR #58 et une CI en échec, 2 contrôles et capture) : « ✗ Pas encore : CI · e2e », « Revue 0/1 fichiers vus », « #58 » ; après avoir vu le fichier dans la revue et l’avoir fermée, « Revue faite » et la CI bloque toujours.
- Défaut trouvé au premier passage et corrigé : la synthèse mettait « CI » en minuscule (« cI · e2e »).
- Reste de l’É3 : les étapes du plan validé et les discussions des collègues.

### 37 — Relecture indépendante des itérations 24 à 36, et corrections

- Un agent a relu le diff des itérations 24 à 36 et signalé 12 défauts ; chacun est vérifié dans le code avant d’être corrigé.
- Tours (défauts 1, 2 et 10) : les instantanés sont retenus par `refs/tily/tours/…` (sans eux, un `git gc` les effaçait et « Annuler » supprimait les fichiers du tour) ; Annuler et Rétablir refusent quand les fichiers du tour ont changé depuis, quand un tour est en cours ou quand un instantané manque, et remettent tout comme avant sur une erreur en cours de route ; les tours d’un worktree recréé au même chemin sont oubliés. 6 tests.
- Tâches (défauts 3, 8, 12) : titre, brief et source des captures bornés à la création (une longue issue bloquait l’enregistrement de la session) ; en mode « Texte », l’issue encore liée est rappelée avec « Délier ».
- File (défauts 5 et 9) : une tâche qui démarre compte dans la limite jusqu’à ce que son Claude travaille, démarrages directs compris ; file pleine refusée sans fermer le dialogue ; une tâche qui ne démarre pas reste dans la file avec son erreur et « Réessayer ».
- Relecteur (défaut 4) : jamais pris pour le Claude de la tâche ni suivi par les tours ; pas de consigne tapée pendant qu’il attend une réponse.
- Revue d’un tour (défaut 11) : remarques ancrées sur la version du tour, « Depuis ma revue » inchangé par l’envoi. 2 tests.
- CI GitLab (défaut 6) : identifiants lus en 64 bits. 1 test. Recadrage (défaut 7) borné à l’image, masques à leur place. Section CI remise à zéro quand la MR change.
- Vérifié dans l’application : tests des itérations 24, 25, 26, 29, 32 et 34 de nouveau verts ; nouveau test (3 contrôles) du recadrage débordant (masque resté à x = 768) et du lien « Délier ».
- Un passage de `dotnet test` a échoué sur un test, puis cinq passages complets sont verts ; le test en cause n’a pas pu être rattrapé (échec rare, sans doute les verrous de fichiers de `GitSandbox`).

### 38 — Étapes du plan validé (É3)

- `TaskPlan` (plan `ExitPlanMode` approuvé lu dans le transcript), `atelier.plan`, `TaskModel.Steps`, outil MCP `tily_task_step`, `taskSteps.ts`, `TaskSteps` dans la vue Tâche, « Étapes n/m » dans le feu vert, consigne de cocher les étapes dans le brief d’une tâche en plan d’abord ; 6 tests.
- Vérifié dans une instance isolée (faux `claude`, transcript avec un plan approuvé, vrai `tily-mcp.exe` de dev, 5 contrôles et capture) : brief avec la consigne, trois étapes lues, étape 2 cochée par `tily_task_step`, feu vert « Étapes 1/3 », numéro hors plan refusé en français.
- Pas vérifié avec le vrai Claude Code : la forme exacte du résultat d’`ExitPlanMode` approuvé (supposée sans `is_error`, d’après la forme des refus notée en mémoire).

### 39 — Discussions de la MR (É3b)

- `ForgeDiscussions` (fils de revue GitHub par GraphQL, discussions GitLab ; lecture seule), `forge.discussions`, `TaskDiscussions` dans la vue Tâche avec « Envoyer à Claude » (pastille `Discussion`), « n discussions ouvertes » dans le feu vert ; 3 tests.
- Vérifié dans une instance isolée (faux `gh.exe` avec un fil ouvert et un résolu, faux `claude`, 7 contrôles et capture) : fil ouvert affiché et fil résolu caché, feu vert « 1 discussion ouverte », appel `gh api graphql … number=58`, Claude reçoit le fil, aucune écriture vers GitHub.
- Reste de l’É3b : répondre et résoudre depuis Tily (écritures vers la forge), fusion automatique.

### 40 — Découper un besoin en lot (É4, premier pas)

- « Découper un besoin » : planificateur Claude dans un onglet « Planificateur » sans focus, outil MCP `tily_lot_propose` (tâches en JSON, réservé au planificateur), lots gardés dans la session (`Batches`), vue du lot en vagues avec dépendances, zones et chevauchements, « Démarrer la vague n » par la file ; `backgroundClaude.ts` partagé avec le relecteur ; 2 tests.
- Vérifié dans une instance isolée (faux `claude`, vrai `tily-mcp.exe` de dev, worktrees réels dans le scratchpad, 10 contrôles et capture) : planificateur briefé et limité à la lecture, onglet en arrière-plan, proposition refusée depuis un autre pane et quand une tâche dépend d’une suivante, lot de 4 tâches en 3 vagues, chevauchement « users » signalé, vague 1 démarrée (deux tâches briefées), vague 2 proposée.
- Reste de l’É4 : suite « sur proposition » quand une dépendance est prête (carte « Démarrer »), branche tirée de la dépendance, groupe « Lot · … », modifier une carte, essai d’intégration du lot.

### 41 — Suite du lot sur proposition (É4)

- `batchStates` (état de chaque tâche du lot par sa branche, prête, fusionnée, démarrable, branche de départ, attentes), « Démarrer » sur une carte prête et « Démarrer les prêtes (n) », départ depuis la branche de la dépendance non fusionnée, groupe « Lot · … » créé avec le premier workspace et tenu contigu (`placeInBatchGroup`).
- Défaut trouvé au premier passage et corrigé : le groupe créé au démarrage de la vague était retiré par la validation (groupe vide), et un workspace ajouté en fin de liste aurait pu casser la contiguïté des groupes et faire refuser la session.
- Vérifié dans une instance isolée (faux `claude`, vrais worktrees, 16 contrôles et capture) : cartes de la vague 1 « En cours », groupe « Lot · … » contenant les deux workspaces, « Page profil » qui attend puis devient démarrable quand « Rôle superviseur » est à relire, « Documentation » qui attend encore, « Page profil » démarrée et partie de la branche de « Rôle superviseur » (son commit est dans l’historique).
- Reste de l’É4 : modifier une carte, essai d’intégration du lot, carte de suite dans « Vous attendent ».

### 42 — Modifier les cartes d’un lot (É4)

- `BatchTaskEditor` : « Modifier » sur une carte non démarrée (titre, brief, zones, dépendances parmi les tâches précédentes), « Retirer du lot » (la suite reprend ses dépendances), « Ajouter une tâche » en fin de lot ; erreurs en français (titre ou brief vide, zone trop longue). `readyTasksOf` unifie les tâches prêtes (carte, en-tête du lot, liste des lots) et l’en-tête de l’Atelier compte les tâches de lot prêtes à démarrer.
- Une tâche ajoutée sans dépendance après le démarrage du lot devient démarrable comme les autres (auparavant seules les tâches avec dépendances l’étaient après la vague 1).
- Vérifié dans une instance isolée (faux `claude`, vrais worktrees, 19 contrôles et capture) : éditeur prérempli, modification enregistrée et vagues recalculées, retrait avec reprise des dépendances, ajout, refus en français, Échap qui ne ferme que l’éditeur, lot modifié dans `session.json`, plus de « Modifier » après démarrage, en-tête « 1 tâche de lot prête à démarrer ».
- Reste de l’É4 : essai d’intégration du lot.

### 43 — Essai d’intégration du lot (É4)

- `BatchTrial` (Core) : remet le worktree d’essai sur la base et fusionne les branches prêtes du lot dans l’ordre (`merged`, `included`, `conflict` avec fichiers puis fusion annulée, `missing`, `failed`) ; refuse tout dossier qui n’est pas un worktree lié sur la branche d’essai, ou qui a des modifications suivies. `atelier.trial` dans `AtelierFeed`, essai gardé dans la session (`BatchTrialStateModel`, validé et borné).
- Web : « Essayer ensemble (n) » dès deux tâches prêtes non fusionnées ; création du worktree d’essai comme une tâche (ports, base répliquée, sans installation pendant la fusion), workspace « Essai · … » dans le groupe du lot, rapport `BatchTrialReport`, consigne à un Claude qui installe, construit et teste sans rien modifier ; « Refaire l’essai » repart de la base ; « Ouvrir l’essai ».
- Tests : 9 tests `BatchTrialTests` (fusion, conflit, déjà dans la base, introuvable, option déguisée en branche, nouvel essai depuis la base, refus sur la copie principale, sur une autre branche, avec modifications, base inconnue) et 2 tests de validation de session.
- Vérifié dans une instance isolée (faux `claude`, vrais worktrees, 21 contrôles et captures) : pas d’essai avant que les tâches soient prêtes, worktree d’essai créé sur develop avec les deux branches fusionnées, consigne remise au Claude de l’essai, workspace dans le groupe du lot, dépôt principal intact, nouvel essai avec conflit sur `app.txt` signalé, worktree propre, consigne renvoyée avec le conflit.
- L’É4 est complète pour la bêta 2. Reste de la bêta 2 : recherche dans le projet et historique d’une ligne.

### 44 — Recherche dans le projet (bêta 2, É13)

- `ProjectSearch` (Core, `git grep`) et `SearchFeed` : casse, mot entier, expression régulière Perl, fichiers non suivis inclus, ignorés et binaires exclus, résultats bornés, erreurs en français ; 8 tests.
- Vue « Recherche » du panneau de droite (loupe, Leader puis /, palette) : résultats par fichier, repliables, clic ou Entrée → aperçu à la ligne, défilée et surlignée ; Ctrl + Entrée → éditeur ; « Envoyer à Claude » joint les résultats.
- L’aperçu affiche désormais le code en lecture seule, coloré (il refusait les `.ts`, `.cs`…), sans changer l’arbre, qui ouvre toujours le code dans l’éditeur ; l’aperçu est aussi monté avec la vue Recherche.
- Leader puis Maj+F, prévu au plan, était pris (le Leader ignore la casse : F = « projects ») : la recherche est sur Leader puis /.
- Vérifié dans une instance isolée (vrai dépôt, 13 contrôles et captures) : Leader puis /, recherche sans casse limitée aux fichiers suivis, casse respectée, « Aucun résultat », expression régulière, expression invalide, aperçu à la ligne 42 surlignée, lecture seule colorée, changement de ligne, repli, « Envoyer à Claude », bouton de la barre d’onglets, palette.
- Reste de la bêta 2 : historique d’une ligne, « # » dans la palette, portée « tous les worktrees du projet ».

### 45 — Historique d’une ligne (bêta 2, É13)

- `GitLineHistory` (Core) : `blame` sur la copie de travail puis `log -L` depuis le commit d’origine, branches contenant chaque commit, référence de MR/PR tirée du message, erreurs en français ; 8 tests. `LineHistoryFeed` (`lines.history`).
- Aperçu : clic droit sur une ligne → « Historique de la ligne n », « Envoyer la ligne n à Claude », « Ouvrir dans l’éditeur à la ligne n » ; panneau d’historique sous l’aperçu (auteur, message, SHA, date, tâche d’origine, #MR) ; clic sur un commit → graphe Git, commit sélectionné.
- Défauts trouvés en essai et corrigés : la tâche d’origine s’affichait aussi sur les commits plus anciens que la tâche (sa branche les contient) ; le graphe ouvert à froid perdait le commit à révéler ; la ligne surlignée passait sous le panneau d’historique.
- Vérifié dans une instance isolée (vrai dépôt à deux auteurs, workspace devenu tâche, 8 contrôles et captures) ; la recherche (it44, 13 contrôles) repasse.
- Reste de la bêta 2 : « # » dans la palette, portée « tous les worktrees du projet », historique depuis le diff.

### 46 — « # » dans la palette (bêta 2, É13)

- La palette cherche dans le contenu quand la saisie commence par « # » : 8 premiers résultats puis « Ouvrir dans la vue Recherche · n résultats », même recherche et mêmes options que la vue Recherche ; `SearchDialog` accepte des éléments non filtrés et signale la saisie (`unfiltered`, `onQueryChange`).
- La recherche se dit « en cours » dès la frappe (pendant les 250 ms d’attente), pour ne plus montrer un instant les résultats de la requête précédente.
- Vérifié dans une instance isolée (vrai dépôt, 8 contrôles et capture) : commandes toujours filtrées, « # » seul, résultats et texte de ligne, ouverture à la ligne 42 avec vue Recherche, aucun résultat, « Ouvrir dans la vue Recherche ».
- Reste de la bêta 2 : portée « tous les worktrees du projet », historique depuis le diff.

### 47 — Portée de la recherche : tous les worktrees (bêta 2, É13)

- `ProjectSearch` cherche dans chaque worktree du dépôt (`WorktreeLister`, 20 au plus, le courant en premier, plafond de 2 000 résultats partagé), chaque fichier étiqueté par sa branche ; 1 test de plus.
- Vue Recherche : « Ce worktree » / « Tous les worktrees » ; étiquette de branche devant le fichier ; résultats, clés de repli, palette « # » et extrait envoyé à Claude préfixés du worktree (`search/searchFiles.ts`).
- Vérifié dans une instance isolée (dépôt et second worktree au contenu différent, 5 contrôles et capture) ; it44 (13) et it46 (8) repassent.
- Reste de la bêta 2 : historique depuis le diff.

### 48 — Historique d’une ligne depuis le diff (bêta 2, É13)

- `GitLineHistory.Of` accepte une révision (blame dans cette révision, fichier absent de la copie de travail admis, révision validée) ; 1 test de plus.
- Diff Git : clic droit sur une ligne → « Historique de la ligne n » (copie de travail ou commit du diff) ou « … supprimée » (HEAD ou parent du commit) ; panneau d’historique sous le diff, révision lue dans l’en-tête ; le panneau accepte l’ancien chemin d’un fichier renommé.
- Vérifié dans une instance isolée (dépôt à deux commits et modification non validée, 7 contrôles et capture) : ligne ajoutée non validée, ligne de contexte et ses deux commits, ligne supprimée lue dans HEAD, ligne du diff d’un commit lue dans ce commit ; it45 (8) repasse.
- La bêta 2 (« Chercher et Lots ») est complète.

### 49 — Tâches terminées (É3b)

- Session : `TaskModel.Conversation` et `DoneTasks` (`DoneTaskModel` : titre, brief, branche, dépôt, issue, MR et lien, fusionnée, conversation, étapes, dates), validés (50 au plus, GUID, lien http(s), bornes) ; 2 tests.
- Web : la dernière conversation du Claude d’une tâche est retenue ; à la suppression de son worktree (quel que soit le chemin), la tâche passe dans « Terminées » en bas de l’Atelier, avec « Reprendre la conversation » (`claude --resume` dans un nouveau workspace sur le dépôt, Atelier fermé), « Ouvrir la MR » et « Oublier ».
- Vérifié dans une instance isolée (vraie tâche et vrai worktree, faux `claude`, 10 contrôles et capture) : conversation retenue, worktree supprimé par le menu du workspace, tâche archivée, ligne « Terminées », reprise refusée quand la conversation n’existe plus, reprise par `--resume` dans le dépôt, Atelier fermé, « Oublier ».
- Reste de l’É3b : répondre et résoudre les discussions de MR/PR, fusionner quand tout est vert.
- Tests : `GitSandbox.Dispose` réessaie la suppression du dossier (10 fois, 200 ms) quand un processus le tient encore ; l’échec intermittent observé depuis plusieurs itérations (dossier « utilisé par un autre processus ») venait de là. Deux passages complets verts ensuite.

### 50 — Répondre aux discussions et les résoudre (É3b)

- `ForgeDiscussions.Reply` et `Resolve` (GitHub par mutations GraphQL, GitLab par `glab api`), validations en français ; 6 tests (arguments exacts GitHub et GitLab, refus sans appel). `forge.reply` et `forge.resolve` dans `ForgeFeed`.
- Vue Tâche : `DiscussionItem` avec « Répondre » (champ, Ctrl + Entrée, Échap) et « Résoudre », dernière réponse affichée, rechargement après action, erreur sous le fil.
- Vérifié dans une instance isolée avec un faux `gh` à état (aucune écriture sur un vrai GitHub, 8 contrôles et capture) : boutons, réponse vide refusée, Échap, mutation de réponse avec le texte exact, fil rechargé avec la réponse, mutation de résolution, fil retiré, aucune autre écriture.
- Non vérifié avec un vrai `gh`/`glab` : la forme exacte des mutations contre une vraie PR/MR.
- Reste de l’É3b : fusionner quand tout est vert.

### 51 — Fusionner quand tout est vert (É3b)

- `ForgeAutoMerge` (Core) : autorisation du dépôt et état (`gh repo view`, `gh pr view --json autoMergeRequest` ; `merge_when_pipeline_succeeds` sur GitLab), activation (`gh pr merge --auto` avec la méthode permise ; `PUT …/merge` sur GitLab), désactivation, refus traduits ; 11 tests. Relais `forge.autoMerge` et `forge.setAutoMerge`.
- Vue Tâche : « Fusionner quand tout est vert » sous le feu vert, actif seulement quand il ne reste que la CI et les approbations (`autoMergeBlocker`), second clic de confirmation, état « Fusion automatique : … » avec « Désactiver », raison affichée quand le dépôt ne l’autorise pas.
- Banc de test recréé dans `%TEMP%\tily-atelier-266` (`tily.mjs`, faux `gh` : `bin-gh\gh.exe` qui relaie à `fake-gh.mjs`, état et journal par `FAKE_GH_STATE` et `FAKE_GH_LOG`, `git.json` sans fetch automatique).
- Vérifié dans une instance isolée (faux `gh`, 12 contrôles et captures) : bouton désactivé tant que la revue n’est pas faite, actif quand seule la CI attend, confirmation, Annuler sans écriture, `pr merge 58 --repo github.com/equipe/rachel --auto --merge` exact, `--disable-auto`, refus « aucune règle de protection » en français, dépôt sans fusion automatique, aucune fusion directe.
- Non vérifié avec un vrai `gh`/`glab` : le comportement de `--auto` sur une PR déjà fusionnable et la réponse de GitLab sans pipeline.

### 52 — Clore l’issue au nettoyage (É3b)

- `ForgeIssues.Close` (`gh issue close`, `PUT …/issues/<n>` avec `state_event=close` sur GitLab) ; 3 tests. Relais `forge.closeIssue`.
- « Nettoyer… » d’une tâche née d’une issue : ligne « Issue · Clore l’issue #142 » cochée dans la confirmation de suppression du worktree ; l’issue est close dans le worktree encore présent, puis la suppression part ; réussite ou échec dans la barre de statut.
- Vérifié dans une instance isolée (vrai worktree, faux `gh`, session préparée avec `issue`, 10 contrôles et capture) : case cochée, décochable, Annuler sans écriture, case recochée à la réouverture, `issue close 142 --repo github.com/equipe/rachel` exact lancé dans le worktree, worktree supprimé ensuite, message, tâche dans « Terminées ».
- Non vérifié avec un vrai `gh`/`glab` : fermeture d’une issue déjà close.

### 53 — Démarrer la suite d’un lot sans demander (É4)

- `BatchModel.AutoContinue` et `batch.autoContinue` ; case « Démarrer la suite sans me demander » dans la vue du lot (lots avec dépendances) ; `trackBatchContinuations` (agents, MR, 30 s) démarre les tâches prêtes des lots cochés par `startReadyBatchTasks`, jamais la vague 1, rien quand la file est pleine.
- Faux `claude` recréé (`bin\claude.cmd` → `fake-claude.mjs`, journal `FAKE_CLAUDE_LOG`), `projects.json` du banc vers des dossiers du scratchpad.
- Vérifié dans une instance isolée (vrais worktrees, faux `claude`, état d’agent simulé, 9 contrôles et capture) : case décochée puis cochée et gardée dans `session.json`, rien avant la vague 1, vague 1 manuelle, suite qui attend une dépendance au travail, « Page profil » démarrée seule quand « Rôle superviseur » passe à relire, partie de sa branche, message.
- Piège : un changement de modèle C# exige `dotnet build` de l’hôte avant l’essai ; sinon le champ est perdu à l’écriture de la session.

### 54 — Relire la MR d’un collègue : ouverture (É12)

- Portée de revue `MergeRequest` : `MergeRequestReviewRefs` récupère la PR (`refs/pull/<n>/head`) ou la MR (`refs/merge-requests/<n>/head`) et sa cible sous `refs/tily/revues/<n>/…` sans toucher à la copie de travail ; état « vu » et remarques à part (`mr:<n>`), remarques ancrées sur la version de la MR ; 7 tests (`MergeRequestReviewTests`).
- Web : « Relire dans Tily » dans le menu d’une MR/PR ouverte de la vue Git, en-tête de revue avec référence, titre, auteur, branches ; pas d’envoi à Claude dans cette portée.
- Banc : faux `ssh` (`GIT_SSH_COMMAND` → `fake-ssh.mjs`, `FAKE_SSH_REPO` : dépôt nu local) pour qu’un `origin` en `git@github.com:…` se récupère sans réseau ; faux `gh` paramétrable (`FAKE_GH_NUMBER`, `_BRANCH`, `_BASE`, `_TITLE`, `_AUTHOR`, `_AUTHOR_NAME`).
- Vérifié dans une instance isolée (7 contrôles et capture) : PR listée, menu « Relire dans Tily », en-tête « #63 Export CSV des dossiers · Camille D. · feat/export-csv → develop », fichiers de la PR seuls, branche `feat/ma-tache` et `a.txt` modifié intacts, `refs/tily/revues/63/source` sur le commit du collègue, pas d’envoi à Claude.
- Reste de l’É12 : fils de discussion à leur ligne (répondre, résoudre), publication (commenter, demander des modifications, approuver), « Tester dans un worktree ».

### 55 — Publier la revue d’une MR (É12)

- `ReviewService.Publication` (remarques en brouillon avec ancienne ligne des contextes, refus hors du diff) et `ForgeReviews.Publish` (GitHub : une revue de PR ; GitLab : notes en brouillon positionnées, `bulk_publish`, `approve` / `unapprove`) ; 9 tests.
- Revue de MR : « Publier la revue (n) » / Ctrl + Entrée → avis (Commenter, Demander des modifications, Approuver) et message, publication, remarques « Publiée ».
- Vérifié dans une instance isolée (faux `ssh` et faux `gh` qui journalise le corps envoyé, 13 contrôles et capture) : remarque en brouillon sur la ligne 3, panneau, demande de modifications sans message refusée sans appel, revue `APPROVE` exacte (`commit_id` du collègue, message, remarque `a.txt` ligne 3), remarque « Publiée », message de statut.
- Non vérifié avec un vrai `gh`/`glab` : la revue GitHub sur une vraie PR, les notes GitLab positionnées (notamment `old_line` d’un contexte).
- Reste de l’É12 : fils de discussion existants à leur ligne (répondre, résoudre), « Tester dans un worktree ».

### 56 — Fils de discussion dans la revue d’une MR (É12)

- Revue de MR : « Fils ouverts n » en tête des remarques (`DiscussionItem` réutilisé, sans « Envoyer à Claude », place cliquable vers le fichier et la ligne), ◆ dans la gouttière du diff à la ligne de chaque fil, relus chaque minute.
- Écart au plan : les réponses et résolutions partent aussitôt sur la forge (comme dans la vue Tâche), au lieu d’attendre la publication de la revue ; garder une réponse en brouillon demanderait une revue GitHub en attente (`pullRequestReviewId`) et une `draft_note` GitLab rattachée au fil.
- Vérifié dans une instance isolée (faux `ssh`, faux `gh` à état qui traite les mutations de réponse et de résolution, 9 contrôles et capture) : seul le fil ouvert listé, pas d’envoi à Claude, clic → `export.cs` et ◆ ligne 1, réponse publiée avec le texte exact, fil résolu retiré, plus de ◆.
- Reste de l’É12 : « Tester dans un worktree ».

### 57 — Tester la MR d’un collègue dans un worktree (É12)

- Worktrees : une base `refs/…` est prise telle quelle (sans préfixe de remote ni fetch) ; 1 test.
- Revue de MR : « Tester dans un worktree » ferme la revue et ouvre le formulaire prérempli (`revue/<n>` depuis `refs/tily/revues/<n>/source`, premier message de Claude : installer et lancer sans rien modifier ni pousser).
- Vérifié dans une instance isolée (faux `ssh`, faux `gh`, faux `claude`, 7 contrôles et captures) : formulaire prérempli, worktree `rachel-63` sur le commit du collègue et la branche `revue/63`, Claude lancé dans le worktree avec la consigne, copie principale intacte.
- Piège du banc : l’en-tête de la revue se recompose à l’arrivée du résumé ; attendre « fichiers vus » avant de cliquer un bouton de l’en-tête, sinon le clic tombe à côté.
- L’É12 est complète, sauf la publication différée des réponses aux fils (voir 56).

### 58 — Chaque Claude lancé par Tily utilise le serveur MCP de son instance

- Retour de l’utilisateur : le chef d’une mission n’orchestrait pas. Cause : `~/.claude.json` déclare `tily` vers `C:\Program Files\Tily Beta\tily-mcp.exe` (2.9.0-beta.1), sans les outils de l’Atelier ; la consigne du chef dit alors « fais le travail toi-même ».
- `ClaudeCli` : `<données>\claude-mcp.json` écrit au démarrage (serveur `tily` vers le `tily-mcp.exe` de l’instance), `--mcp-config '<fichier>'` ajouté en fin de chaque commande `claude` de Tily (missions, agents, tâches, relecteur, planificateur, reprises, worktrees et clones avec Claude) ; 3 tests.
- Vérifié avec le vrai Claude Code 2.1.336 (`claude -p` d’une ligne) : sans l’option, pas de `mcp__tily__tily_agent_start` ; avec, présent. Vérifié dans une instance isolée (test du lot, 9 contrôles) : le Claude de la tâche reçoit l’option et le fichier vise l’exécutable de développement.
- Non vérifié : une vraie mission orchestrée de bout en bout par un vrai Claude.

### 59 — Autonomie des tâches et confirmation du mode bypass

- Retour de l’utilisateur : Claude pas assez autonome (popup « Bypass Permissions », commandes demandées une à une dans les tâches).
- Tâches : « Autonomie de Claude » (Tout par défaut → `bypassPermissions`, Modifications → `acceptEdits`, Tout sur demande), gardée dans la file (`QueuedTaskModel.Autonomy`, validée), lots en autonomie totale.
- Tâches et missions en autonomie totale : case « Ne plus faire confirmer le mode Bypass Permissions » (décochée, absente une fois réglé), qui écrit `skipDangerousModePermissionPrompt: true` dans le `settings.json` de Claude Code (`ClaudeBypassPrompt`, 3 tests), comme l’a choisi l’utilisateur.
- Vérifié dans une instance isolée (`CLAUDE_CONFIG_DIR` jetable, faux `claude`, 7 contrôles et capture) : défaut, case masquée hors autonomie totale, réglage écrit, Claude lancé en `bypassPermissions` avec `--mcp-config`, case absente ensuite, seconde tâche en `acceptEdits`.
- Non vérifié : que le vrai Claude Code saute bien l’avertissement avec ce réglage (documenté, portée utilisateur).

### 60 — « Bien démarrer » (bêta 3, É14)

- `OnboardingRepository` (`onboarding.json`) et `OnboardingFeed` ; statistique `firstSteps`, succès « Premiers pas » (5 gestes) qui offre un nouveau chapeau, le casque de chantier (`hardHat`, dessiné en pâte à modeler, lampe qui clignote) ; 4 tests.
- Carte « Bien démarrer n/5 » en tête de l’Atelier : gestes cochés en les faisant (projet ouvert, Claude signalé dans un pane, tâche créée, « Envoyer à Claude » avec pastilles, revue ouverte), lancés d’un clic, repliable, « Masquer ».
- Vérifié dans deux instances isolées (10 contrôles et capture) : 0/5, `claude` tapé avec `--mcp-config`, geste coché quand Claude se signale, repli ; reprise à 4/5, « Relire une tâche » ouvre la revue, 5/5, succès débloqué (« Casque de chantier rejoint la garde-robe »), « Masquer » retenu.
- Non vérifié à l’œil : le dessin du casque sur un compagnon.
- Reste de l’É14 : l’assistant de premier lancement (projets, outils, intégration Claude, visite).

### 61 — Assistant de premier lancement (bêta 3, É14)

- `ToolDetection` (Git, Claude Code, éditeur, gh, glab, avec la commande d’installation), relais `onboarding.tools`, `firstLaunch` dans `app.hello` ; 2 tests.
- « Bienvenue dans Tily » en quatre étapes (Projets, Outils, Claude Code, Visite), ouvert au premier lancement, rouvert par la palette, fin retenue (`onboarding.wizardDone`).
- Défaut trouvé à l’essai et corrigé : au premier lancement, réglages et projets arrivent après l’ouverture ; le champ suit les préférences tant qu’il n’est pas modifié et l’assistant demande la liste des projets.
- Vérifié dans une instance isolée (11 contrôles et captures) : ouverture au premier lancement, dossier et projets, outils trouvés (faux `claude` et faux `gh`), « Se connecter », hooks installés dans le `settings.json` jetable, visite, fin retenue, pas d’assistant au lancement suivant, palette, Échap.
- Non vérifié : « Activer » le serveur MCP, que `ClaudeMcpInstaller` écrit dans le vrai `~/.claude.json` (il ne suit pas `CLAUDE_CONFIG_DIR`) ; « Se connecter » avec un vrai `gh`.

### 62 — Configuration d’équipe : tâches (bêta 3, É15)

- `TeamConfig` (Core, `.tily/equipe.json`, normalisé et sûr), relais `team.config` ; 5 tests.
- « Nouvelle tâche » applique la configuration du dépôt (base, plan d’abord, convention de branche avec `{issue}` et `{titre}`, aussi pour les issues et les modèles), la signale, et affiche l’erreur d’un fichier illisible ; « Créer la MR » préremplit les reviewers de l’équipe.
- Banc : `startTily` marque l’assistant de premier lancement comme fait (option `wizard: true` pour le voir) ; sinon il recouvre les dialogues des tests.
- Vérifié dans une instance isolée (4 contrôles et capture) : signalement, base `main` et plan d’abord, branche `feat/export-csv-des-dossiers` sans issue, fichier illisible.
- Non vérifié à l’écran : les reviewers préremplis dans le formulaire de MR (il faut un faux `gh` qui rende membres et labels).
- Reste de l’É15 : commandes partagées des worktrees avec confiance, onglets de démarrage, écran de configuration.

### 63 — Configuration d’équipe : commandes partagées et confiance (bêta 3, É15)

- `TeamTrust` (`equipe-confiance.json`, empreinte des commandes par dépôt), `team.config` rend commandes et confiance, et approuve sur demande ; 3 tests.
- « Nouvelle tâche » : commandes partagées listées tant qu’elles ne sont pas approuvées (« Pas maintenant », « Faire confiance ») ; approuvées, elles remplacent l’installation et s’enchaînent dans le pane d’installation du worktree ; une tâche de la file relit la configuration avant de démarrer.
- Vérifié dans une instance isolée (vrai worktree, 6 contrôles et capture) : liste des commandes, confiance retenue, pane d’installation qui lance `echo installation-equipe ; echo apres-creation` dans le worktree, confiance redemandée après un changement, « Pas maintenant ».
- Reste de l’É15 : onglets de démarrage, écran de configuration (et commandes partagées dans le formulaire de worktree manuel).

### 64 — Configuration d’équipe : onglets de démarrage (bêta 3, É15)

- `startup.tabs` dans `.tily/equipe.json` (nom et commande, ou nom et adresse http(s)) ; les commandes passent par la confiance ; 2 tests.
- Workspace d’une tâche : onglets ajoutés après celui de Claude, terminal lancé en arrière-plan dans le worktree, pane navigateur sur l’adresse.
- Vérifié dans une instance isolée (vrai worktree, 4 contrôles et capture) : confiance demandée pour la commande, trois onglets, « Front » navigateur sur `http://localhost:5173`, « Serveur » qui a lancé sa commande dans le worktree sans être affiché.
- Décision de l’utilisateur (4 décembre 2026) : pas de succès 3.0.

### 65 — Écran « Configurer le projet pour l’équipe… » (bêta 3, É15)

- `TeamConfig.Save` (normalisé, `.tily/equipe.json` et `.tily/relecteur.md`), relais `team.save` ; 3 tests.
- Écran à quatre sections (Tâches, Worktrees, Démarrage, Revue), ouvert par la palette, Ctrl + Entrée enregistre.
- Vérifié dans une instance isolée (6 contrôles et capture) : ouverture sur le dépôt, saisie de toutes les sections, fichiers écrits, message, relecture à la réouverture.
- L’É15 est complète, hors « Enregistrer et créer la MR » et les commandes partagées dans le formulaire de worktree manuel.

### 66 — Compagnons de chantier (bêta 3)

- Compagnon du Claude d’une tâche : casque de chantier frappé du numéro de l’issue, panneau « À relire ! » quand la tâche attend ; ola des compagnons d’un lot à la fusion d’une de ses tâches (pas au démarrage).
- Défaut vu à l’œil et corrigé : le numéro chevauchait la lampe du casque ; le casque de chantier des tâches n’a ni lampe ni nervure.
- Vérifié dans une instance isolée (compagnons activés, état d’agent simulé, captures) : « #142 » sur le casque, panneau « À relire ! » à la fin du tour.
- Non vérifié : la ola (il faut une vraie fusion vue par la forge).
- Décision de l’utilisateur : pas de succès 3.0.

### 67 — Bilan de tâche « Tâche bouclée »

- Vue Tâche, MR fusionnée : carte « Tâche bouclée · #58 » (durée, tours, fichiers, remarques) et « Copier l’image » (canvas, comme le bilan de l’année).
- Vérifié dans une instance isolée (faux `gh` à PR fusionnée, 3 contrôles et capture) : carte, chiffres, image copiée.
- La durée part de la dernière mise à jour de la MR fusionnée (pas d’heure de fusion lue).

### 68 — Commandes partagées dans le formulaire de worktree (É15)

- « Créer un worktree » : configuration d’équipe du dépôt chargée, `TeamTrustBox` (extrait de « Nouvelle tâche »), commandes approuvées composées avec l’installation à la création.
- Banc : le `.claude.json` jetable déclare le serveur `tily` (sinon, depuis que `ClaudeMcpInstaller` suit `CLAUDE_CONFIG_DIR`, le relais MCP de l’instance n’écoute pas et la lecture des panes échoue) ; it63 et it64 rejoués.
- Vérifié dans une instance isolée (vrai worktree, 3 contrôles) : commandes proposées, confiance, `echo apres-worktree` lancé dans le terminal du worktree.

### 69 — Correctifs de la relecture indépendante des itérations 51 à 68

- `--mcp-config` entre guillemets doubles (PowerShell, cmd, bash ; omis si le chemin contient `" “ ” „ $ `` ` `` %`), placé avant `--` quand le message commence par « - » ; ajouté aussi à « Claude à côté », à l’onglet Claude et à l’essai de lot.
- Commandes d’équipe du worktree rangées avec l’opération de création (plus lues sur le brouillon courant) ; dépôt changé : configuration remise à zéro ; installation d’équipe selon la case cochée ; `replicateDatabase` appliqué ; confiance accordée seulement aux commandes affichées.
- Autonomie : entrée de file ancienne → « Tout sur demande » ; autonomie des tâches d’un lot choisie dans la vue du lot ; suite automatique seulement quand les dépendances ont une MR.
- Panneau de publication remis à zéro à la fermeture et à l’ouverture d’une revue ; branche sans `//` ; écran d’équipe : saisie invalide refusée en français, fichier illisible jamais écrasé.
- Non corrigé, connu : publication GitLab non atomique (un échec en cours laisse des notes en brouillon, publiées au nouvel essai) ; l’issue est close avant la suppression du worktree même si celle-ci échoue ensuite.
- Rejoués : it53 (adapté : la suite attend la MR), it55, it59, it62, it63, it65, it68.

### 70 — Rouvrir le dernier écran (virage « s’écarter des terminaux »)

- Demande de l’utilisateur (4 décembre 2026) : s’écarter des terminaux, dans la 3.0 — parler à Claude sans terminal (conversation dans la vue Tâche), l’Atelier au centre, Claude en arrière-plan, bascule complète des tâches et missions, terminaux en second plan, « Ouvrir dans un terminal » pour reprendre la conversation, rouvrir le dernier écran utilisé.
- `session.screen` (`atelier`, `missions`) retenu et rouvert au démarrage ; vérifié dans une instance isolée (3 contrôles).

### 71 — Protocole de Claude Code sans terminal (virage, étape 1)

- Sondes réelles (Claude Code 2.1.336, modèle haiku, dépôt jetable), accord de l’utilisateur. Constaté :
  - `claude -p --input-format stream-json --output-format stream-json --verbose` garde un processus sur plusieurs tours ; entrée : `{"type":"user","message":{"role":"user","content":"…"},"parent_tool_use_id":null}` par ligne ; chaque tour émet `system/init` (session, `permissionMode`), `assistant`, `user` (résultats d’outils), `result`. Même `session_id` d’un tour à l’autre. Sans option, le mode vaut `auto`.
  - `--permission-prompt-tool stdio` : les autorisations arrivent en `control_request` `can_use_tool` (`request_id`, `tool_name`, `input`, `description`, `permission_suggestions`, `tool_use_id`) ; réponse `{"type":"control_response","response":{"subtype":"success","request_id":…,"response":{"behavior":"allow","updatedInput":…}}}` (ou `deny` + `message`). `echo` est approuvé d’office ; `Write` demande.
  - `AskUserQuestion` et `ExitPlanMode` passent par le même `can_use_tool` ; on répond par `updatedInput.answers` (question → libellé) ou par `allow` du plan.
  - Interruption : `{"type":"control_request","request_id":…,"request":{"subtype":"interrupt"}}` → `control_response` puis `user` « [Request interrupted by user] » et `result` `error_during_execution` (`is_error`, sans `result`).
  - `--include-partial-messages` : `stream_event` `content_block_delta` / `text_delta`.
  - Les hooks de l’utilisateur (SessionStart) tournent aussi en `-p`.
- `ClaudeStreamParser` (événements `ChatEventModel` : started, text, textDelta, tool, toolResult, permission, question, plan, finished, interrupted), `ClaudeStreamInput` (message, allow, deny, réponses, interruption, arguments) ; 11 tests sur les traces anonymisées (`tests/…/ClaudeStream/Traces`).

### 72 — Tâches sans terminal : conversation dans la vue Tâche (virage, étapes 2 à 4)

- `ClaudeChats` (Core) et `ChatFeed` (hôte) : un `claude -p` en flux JSON par tâche, ouvert sur plusieurs tours, autorisations et questions par le canal de contrôle, état d’attente et de fin écrit pour le pane de la tâche, sondes fusionnées avec celles des terminaux (sinon le terminal sans enfant effaçait l’état).
- Web : `chat/` (store, actions), `TaskConversation`, `ChatEntryView` ; « Nouvelle tâche » ne tape plus `claude` dans un terminal : l’installation tourne dans le terminal de la tâche et la conversation démarre avec le brief. « Envoyer à Claude » et les remarques vont dans la conversation. « Ouvrir dans un terminal » et « Reprendre la conversation ».
- Défaut évité : la recherche de `claude` prenait `claude.exe` n’importe où dans le `PATH` avant `claude.cmd` ; elle suit maintenant l’ordre du `PATH`.
- Vérifié dans une instance isolée avec un faux `claude` en flux JSON (8 contrôles et captures) : arguments (flux, `stdio`, serveur MCP, `bypassPermissions`, `TILY_PANE_ID`, dossier du worktree), brief et réponse, autorisation en boutons et état « en attente », question en un clic, interruption, reprise dans un terminal par `claude --resume`. Rejoués : it53, it59, it63 (adapté : plus de pane d’installation séparé), it64.
- Reste du virage : missions (chef et agents) sans terminal, Atelier au centre, revue et tours branchés sur la conversation, historique d’une conversation après un redémarrage.

### 73 — Missions sans terminal : chef et agents en conversation dans l’Atelier (virage, étape 5)

- Chef et agents lancés en `claude -p` (`startMissionChat`), consigne en premier message, plus d’attente du « prêt » ni de presse-papiers. `tily_agent_start` rend la main aussitôt, `tily_agent_message` écrit dans la conversation, `tily_agent_wait` voit le début d’un tour au changement d’état de l’agent.
- Écran Atelier : un onglet par Claude de la mission avec sa conversation, onglet « Terminaux » en second plan, « Ouvrir dans un terminal » (même autonomie), « Reprendre la conversation ». « Arrêter » / « Reprendre » / « Nouvelle exécution » / « Fermer » arrêtent et relancent les conversations (`atelier.resumed` rend la session vérifiée).
- Défauts évités : l’état d’un pane sans terminal n’était publié à aucune fenêtre (publié maintenant à la principale) ; un processus arrêté puis relancé sur le même pane retirait le nouveau et signalait sa fin ; un pane retiré (agent arrêté, workspace fermé) laissait tourner sa conversation (`stopMissingChats`).
- Composant générique `ChatConversation` (vue Tâche et Atelier). Consignes et descriptions MCP sans « terminal ».
- Vérifié dans une instance isolée avec le faux `claude` (14 contrôles) : lancement du chef (flux, bypass, MCP, dossier), conversation dans l’Atelier sans terminal, agent par `tily_agent_start` via `tily-mcp.exe`, attente vue par `tily_agent_wait`, question répondue dans l’Atelier, `tily_agent_message`, arrêt, reprise sur les deux conversations, terminaux en second plan, reprise dans un terminal, `tily_agent_stop`. Rejoués : it72, it59, it53, it63, it64.
- Reste du virage : historique d’une conversation après un redémarrage, essai de lot (encore en terminal), revue et tours branchés sur la conversation.

### 74 — Historique d’une conversation après un redémarrage (virage, étape 6)

- `ClaudeTranscript` (Core) relit la transcription de Claude Code (`projects\*\<session>.jsonl`) en événements de conversation : messages tapés (`userText`, nouveau), textes, outils et résultats, interruptions ; sans les lignes méta, de sous-agents ni de requêtes, 300 derniers. 3 tests (trace synthétique au format relevé sur une vraie transcription).
- `chat.history` (hôte, hors du fil de l’interface) ; `ChatConversation` le demande pour une conversation arrêtée et vide dont la session est retenue (tâche ou Claude de mission).
- Défauts évités : le relais écrivait « au travail » après avoir écrit à Claude, si bien qu’une demande d’autorisation arrivée aussitôt était écrasée (le contrôle « attend » d’it72 échouait par intermittence) ; « Reprendre Claude » (reprise dans un terminal) s’affichait dans l’en-tête du pane d’une tâche en conversation ; la bascule « Terminaux » de l’Atelier pouvait être masquée par un toast, elle suit maintenant les onglets des agents.
- Vérifié dans une instance isolée, Tily fermé puis rouvert (it74, 4 contrôles) : historique du chef dans l’Atelier rouvert, historique de la tâche, pas de « Reprendre Claude », reprise sur la même session avec l’historique gardé. Rejoués : it72 (deux fois), it73. Harnais : option `ready` de `startTily` (une instance rouverte sur l’Atelier n’affiche aucun pane).
- Reste du virage : essai de lot (encore en terminal), revue et tours branchés sur la conversation.

### 75 — Relecteur, planificateur et essai de lot sans terminal (virage, étape 7)

- `ClaudeChatProfiles` (Core) : profils `planner`, `reviewer`, `trial`, mode `default` et `--allowedTools` fixés par l’hôte (l’interface ne passe qu’un nom de profil) ; `ReviewReviewer.Command` en dérive. `PaneModel.Chat` validé.
- Web : `startBackgroundChat` remplace `startBackgroundClaude` (planificateur, relecteur) ; l’essai d’un lot démarre sa conversation avec la consigne après la fusion des branches (worktree d’essai créé sans `claude`), un nouvel essai lui écrit dans la même conversation. `PaneChat` montre la conversation par-dessus le terminal du pane, bascule « Terminal » / « Conversation », « Ouvrir dans un terminal » rend le pane à son terminal.
- Défauts évités : la couche de liens de xterm passait au-dessus d’un recouvrement en `z-[1]` et prenait les clics (focus dans le terminal caché) : recouvrement en `z-10` et champ de message en `data-overlay-default`, que `focusPane` préfère au terminal.
- Vérifié dans une instance isolée (it75, 8 contrôles) : relecteur (flux, outils limités dont `Bash(git diff:*)`, pas de `Write`, MCP), sa conversation dans son onglet, pas de « Reprendre Claude », bascule terminal / conversation, message depuis le pane, planificateur (outils limités) et sa conversation. Non vérifié de bout en bout : l’essai de lot (deux branches de tâches prêtes demandent des worktrees et des états d’agent réels) ; son chemin passe par les mêmes fonctions que le relecteur.
- Reste du virage : revue et tours branchés sur la conversation (les remarques y arrivent déjà).

### 76 — Un message pour un Claude arrêté ne part plus dans le shell

- `typeToClaude` (« Prévenir Claude » après l’annulation d’un tour, nouvel essai d’un lot, relecture redemandée) collait le texte dans le PowerShell du pane et le validait quand la conversation de ce pane était arrêtée (après un redémarrage par exemple). `sendToConversation` (`chat/chatRouting.ts`) relance maintenant la conversation du pane (tâche, mission ou profil) avec ce message, sur sa session retenue ; un Claude repris dans un terminal reçoit toujours le texte au terminal.
- Vérifié : typage, lint, it72 à it75 rejoués. Le chemin lui-même (tour annulé, essai relancé) n’est pas couvert de bout en bout par le harnais.

### 77 — « Envoyer à Claude » vers une conversation arrêtée

- `claudeRecipients` liste aussi un pane sans Claude qui tourne mais dont la conversation se reprend (tâche avec sa conversation retenue, Claude de mission ou de profil avec sa session) ; `deliverToClaude` passe par `sendToConversation`, qui la relance avec le message. Avant, « Message à Claude… » d’une tâche arrêtée répondait « Aucun Claude Code choisi ».
- Vérifié (it74 étendu, 5 contrôles, Tily fermé puis rouvert) : « Reprendre la conversation » du chef, puis « Message à Claude… » de la tâche qui relance sa conversation sur la même session avec le message, historique gardé. Rejoués : it72, it75, it54, it53.

### 78 — Session gardée quand une conversation s’arrête

- `trackClaudeSessions` oubliait la session d’un pane hors mission dès que son Claude disparaissait (règle pensée pour un Claude en terminal qu’on quitte) : le relecteur, le planificateur, l’essai d’un lot et le pane de conversation d’une tâche perdaient ainsi « Reprendre la conversation » et leur historique après un arrêt de leur processus. Ces panes gardent maintenant leur session, comme ceux des missions.
- it75 étendu (9 contrôles) : Tily fermé puis rouvert, le pane du relecteur réaffiche sa conversation et propose la reprise. Ce contrôle passe aussi par la session écrite avant la fermeture ; l’arrêt du seul processus de Claude, qui déclenchait l’oubli, n’est pas provoqué par le harnais. it74 rejoué.

### 79 — Textes allégés (Atelier, Tâche, revue, lots, MR)

- Demande de l’utilisateur : « trop de texte un peu partout », concis comme côté terminal. Choix : Atelier et missions, vue Tâche et Nouvelle tâche, revue, lots et MR ; une ligne visible et le détail en infobulle ; infobulles et messages de statut raccourcis aussi ; boutons, onglets et titres inchangés ; consignes à Claude et messages MCP intacts.
- 47 fichiers web. Exemples : case d’approbation du dossier de l’Atelier et case du mode bypass réduites à leur libellé (le détail, dont ce que Tily écrit et où, en infobulle) ; états vides en une ligne ; « ✓ Fusion automatique : #58 ».
- Vérifié : lint, build, batterie e2e it51 à it75 (it51 adapté à la nouvelle confirmation ; it70 et it75 ont échoué une fois chacun par intermittence, puis passé), captures avant / après.
