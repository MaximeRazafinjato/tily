# Document de Passation

## Objectif

Livrer Tily 3.0 « L’atelier d’agents » : faire de Tily l’endroit où l’on confie une tâche à Claude Code, où on lui montre ce qu’on voit, où on relit son travail et où on le livre, sans copier-coller.

- Issue unique : **#266** (`MaximeRazafinjato/tily`).
- Branche : **`feat/266-atelier`**, poussée, non fusionnée ; `develop` y a été fusionnée le 4 décembre 2026 (publication automatique des bêtas et des versions stables par GitHub Actions).
- Copie de travail : **`D:\Projets\Tily`** (le dépôt principal, sur la branche de l’atelier).
- Plan fonctionnel (15 écrans É1 à É15, 5 bêtas) : `.claude/plans/tily-3.0-atelier-plan-fonctionnel.html`, versionné.
- État détaillé de l’implémentation : **`ATELIER_LOG.md`** à la racine du worktree, une entrée par itération avec ce qui a été fait, comment c’est vérifié et ce qui reste. **À lire en premier.**

Le travail se fait en boucle autonome, itération par itération, chacune vérifiée puis poussée. Itérations 51 à 57 le 4 décembre 2026.

## Progression actuelle

68 itérations, toutes vérifiées dans une instance isolée et poussées. Dernier commit de code : `9adfbbc` (README : `8781406`).

- **Lint, build et tests** passent : 1571 tests xUnit.

**Bêta 3 (itérations 60 à 68) : terminée**, hors décisions de l’utilisateur : **pas de succès 3.0**, **pas d’installeur signé** (aucun certificat), winget retiré de `develop`.

- É14 : « Bien démarrer » (5 gestes, `onboarding.json`, succès « Premiers pas » et casque de chantier `hardHat`) et l’assistant « Bienvenue dans Tily » (premier lancement, palette).
- É15 : `.tily/equipe.json` (`TeamConfig`) pour les tâches (branche, base, plan d’abord, reviewers), commandes partagées avec confiance (`TeamTrust`) dans « Nouvelle tâche » et « Créer un worktree », onglets de démarrage, écran « Configurer le projet pour l’équipe… » (écrit aussi `.tily/relecteur.md`). Non fait : « Enregistrer et créer la MR ».
- Compagnons de chantier (casque « #issue », panneau « À relire ! », ola du lot à la fusion) et bilan « Tâche bouclée » copiable en image.
- README à jour des fonctions 3.0 ; captures de la release à faire au moment de la publier.
- Banc : `startTily` marque l’assistant comme fait (option `wizard: true`) et déclare `tily` dans le `.claude.json` jetable (le relais MCP n’écoute que si le serveur est déclaré, et `ClaudeMcpInstaller` suit maintenant `CLAUDE_CONFIG_DIR`).

**Retour de l’utilisateur du 4 décembre 2026 (« les Claude ne sont pas assez indépendants »), traité en 58 et 59**

- Le chef de mission n’orchestrait pas : `~/.claude.json` déclarait `tily` vers le `tily-mcp.exe` de Tily Beta 2.9, sans les outils de l’Atelier. Désormais chaque Claude lancé par Tily reçoit `--mcp-config '<données>\claude-mcp.json'` (serveur de son instance), qui l’emporte sur la déclaration globale (vérifié avec Claude Code 2.1.336). L’option est variadique : toujours en fin de commande.
- Tâches : choix de l’autonomie (Tout par défaut, `bypassPermissions`) ; tâches et missions en autonomie totale : case pour écrire `skipDangerousModePermissionPrompt` dans le `settings.json` de Claude Code (choix de l’utilisateur : case à cocher, avec son accord).
- À faire confirmer par l’utilisateur en conditions réelles : mission réellement orchestrée, plus d’avertissement bypass.
- **Spécification** (`docs/specifications-terminal.md`) et architectures (`docs/BACKEND_ARCHITECTURE.md`, `docs/FRONTEND_ARCHITECTURE.md`) sont à jour à chaque itération.

**Bêta 1 (Montrer, Relire, Confier) : terminée** (itérations 1 à 39)

- **Montrer** : Envoyer à Claude, blocs de commandes, erreurs du navigateur, pointer un élément, capture annotée.
- **Relire** : revue de branche, remarques, « Depuis ma revue », tours de l’agent avec annulation, relecteur Claude.
- **Confier** : Atelier, tâches, nouvelle tâche (texte, issue, modèles), limite d’agents et file, vue Tâche, feu vert, étapes du plan, CI, MR pré-remplie, discussions.
- **Écran Atelier** : missions d’agents, chef d’orchestre, missions récurrentes (itérations 9 à 16).

**Bêta 2 (Chercher et Lots) : terminée** (itérations 40 à 48)

- **Lots (É4)**
  - « Découper un besoin » : un Claude planificateur propose les tâches par l’outil MCP `tily_lot_propose`.
  - Vagues et chevauchements de zones.
  - « Démarrer la vague 1 », puis suite proposée quand les dépendances sont prêtes. La branche d’une tâche part de celle de sa dépendance non fusionnée.
  - Groupe de workspaces « Lot · titre ».
  - Cartes modifiables avant démarrage.
  - « Essayer ensemble » : les branches prêtes sont fusionnées dans un worktree d’essai, puis un Claude construit et teste l’ensemble.
- **Chercher (É13)**
  - Vue « Recherche » du panneau de droite, par `git grep` : casse, mot entier, regex Perl, portée « ce worktree » ou « tous les worktrees ».
  - Un résultat s’ouvre dans l’aperçu, à la ligne surlignée. L’aperçu affiche désormais le code en lecture seule.
  - `#` dans la palette cherche dans le contenu.
  - Historique d’une ligne par clic droit dans l’aperçu ou le diff Git : commits, référence MR/PR, tâche d’origine, ouverture dans le graphe.

**É3b (Livrer) : terminée** (itérations 49 à 53)

- **« Terminées »** : une tâche dont on supprime le worktree y est archivée, avec « Reprendre la conversation » (`claude --resume`), « Ouvrir la MR » et « Oublier ».
- **Discussions de MR/PR** : « Répondre » et « Résoudre », par une mutation GraphQL avec `gh`, par `glab api` avec GitLab.
- **« Fusionner quand tout est vert »** (51) : `gh pr merge --auto` (méthode permise par le dépôt) ou `merge_when_pipeline_succeeds` ; actif seulement quand il ne reste que la CI et les approbations.
- **« Clore l’issue »** (52) dans la confirmation de « Nettoyer… », close juste avant la suppression du worktree.
- **Lots** (53) : « Démarrer la suite sans me demander ».

**É12 (Relire la MR d’un collègue) : terminée** (itérations 54 à 57)

- « Relire dans Tily » (menu d’une MR/PR de la vue Git) : revue de la MR sans changer de branche (références `refs/tily/revues/<n>/…`), « vu » et remarques à part.
- « Publier la revue » : Commenter, Demander des modifications, Approuver, avec les remarques à leurs lignes.
- Fils ouverts à leur ligne (◆), « Répondre » et « Résoudre ».
- « Tester dans un worktree » : worktree `revue/<n>` sur la version relue, Claude briefé pour lancer l’application.

**Décisions techniques des itérations 51 à 57, et pourquoi**

- **Fusion automatique** : déléguée à la forge (elle attend la CI et les approbations) ; Tily ne la propose que quand ses propres points (étapes, revue, discussions, brouillon) sont au vert.
- **Issue close avant la suppression** : `gh`/`glab` doivent tourner dans un dossier du dépôt ; le worktree part dans la corbeille dès l’envoi de `worktrees.remove`, d’où l’ordre.
- **Revue d’une MR** : `git fetch` de `refs/pull/<n>/head` (ou `refs/merge-requests/<n>/head`) vers `refs/tily/revues/<n>/source`, ce qui couvre aussi les PR venues d’un fork ; les vues Git listent `--branches --remotes --tags` et ne montrent donc pas ces références.
- **Réponses aux fils immédiates** : écart au plan, qui les voulait en brouillon jusqu’à la publication (il faudrait une revue GitHub en attente et des `draft_notes` GitLab rattachées au fil).
- **GitLab « Demander des modifications »** : publication puis `unapprove` (pas d’état natif fiable par l’API).

**Décisions techniques des itérations 41 à 50, et pourquoi**

- **Worktree d’essai d’un lot** : `BatchTrial` ne le remet à zéro (`reset --hard`) que s’il s’agit d’un worktree lié, sur la branche d’essai, sans modification suivie. La copie de travail de l’utilisateur ne peut donc jamais être écrasée.
- **Recherche par `git grep`** : avec `--untracked`, elle respecte `.gitignore` et ignore les binaires. `-P` sert pour les regex, `-F` sinon.
- **Raccourci de la recherche** : **Leader puis `/`**. Leader puis Maj+F, prévu au plan, était impossible : le Leader ignore la casse et F ouvre déjà les projets.
- **Code dans l’aperçu** : `FilePreview.Read` lit le code sans version, donc en lecture seule. `PreviewTypes.KindOf` est inchangé ; l’arbre ouvre donc toujours le code dans l’éditeur, comme le veut la spécification.
- **Historique d’une ligne** : `blame` sur la copie de travail, ou sur une révision depuis le diff d’un commit, puis `log -L` depuis le commit d’origine.
  - La tâche d’origine n’est affichée que si seuls des branches de tâches contiennent le commit. C’est une approximation : une fois la tâche fusionnée, l’attribution disparaît.
- **Archivage** : il se fait à la confirmation de la suppression du worktree (`confirmWorktreeRemoval`), car les panes et le workspace sont fermés avant même l’appel au backend.
  - La conversation retenue est la dernière annoncée par le Claude de la tâche.
  - `claude --resume` fonctionne depuis n’importe quel dossier ; la reprise se fait dans le dépôt.

**Virage « sans terminal » (itérations 70 à 75, décidé par l’utilisateur le 4 décembre 2026)**

- Claude tourne en `claude -p` flux JSON (`ClaudeChats`, `ChatFeed`), plus dans un terminal : tâches (conversation dans la vue Tâche), missions (chef et agents, un onglet par Claude dans l’écran Atelier, onglet « Terminaux » en second plan), relecteur, planificateur et essai de lot (conversation par-dessus le terminal de leur pane, profils d’outils fixés par l’hôte).
- « Ouvrir dans un terminal » reprend la même conversation dans Claude Code classique ; l’historique d’une conversation arrêtée se relit dans la transcription de Claude Code après un redémarrage.
- Restent en terminal, volontairement : « Lancer Claude » à la main, le worktree créé par `tily_create_worktree` avec Claude, la reprise d’une tâche terminée, la démonstration du premier lancement.
- Faux `claude` du harnais (`fake-claude.mjs`) : flux JSON, autorisation, question, interruption, session par pane (`FAKE_SESSION_PER_PANE`), transcription écrite. Tests it72 à it75.

## Ce qui a fonctionné

- **Tester chaque itération dans une instance isolée de Tily**, jamais dans celle de l’utilisateur :
  - lancer le build (`src/Tily.Host/bin/Debug/net10.0-windows10.0.26100.0/win-x64/Tily.exe`), après avoir copié `web/dist` dans `wwwroot` ;
  - données isolées par `TILY_DATA_DIR`, et `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=<port>` ;
  - piloter l’interface par le protocole DevTools, puis capturer l’écran.
- **Le banc de test** (recréé le 4 décembre 2026) vit dans `%LOCALAPPDATA%\Temp\tily-atelier-266` :
  - `tily.mjs` : `startTily(nom, port, { prepare, extraEnv, keep })` (lance le build Debug après copie de `web\dist`, `TILY_DATA_DIR` et `CLAUDE_CONFIG_DIR` jetables, `git.json` sans fetch automatique, faux binaires en tête du `PATH`), `makeRepo`, `git`, `checker`, `readLog`. Pour préparer une session (tâche avec issue, lot), lancer une première fois, arrêter, modifier `session.json`, relancer avec `keep: true`.
  - `bin\claude.cmd` → `fake-claude.mjs` : faux `claude`, qui journalise arguments, dossier et saisie dans `FAKE_CLAUDE_LOG`.
  - `bin-gh\gh.exe` (projet `fakegh`, relais .NET) → `fake-gh.mjs` : faux `gh`. Variables : `FAKE_GH_LOG` (arguments ; corps envoyés dans `.input`), `FAKE_GH_STATE` (état : `auto`, `merged`, `threads` avec mutations de réponse et de résolution, `closed`, `noAuto`, `clean`), `FAKE_GH_NUMBER`, `_BRANCH`, `_BASE`, `_TITLE`, `_AUTHOR`, `_AUTHOR_NAME`, `FAKE_GH_CWD_LOG`.
  - `fake-ssh.mjs` (`GIT_SSH_COMMAND`, `FAKE_SSH_REPO`) : un `origin` en `git@github.com:…` se récupère depuis un dépôt nu local, sans réseau, tout en restant reconnu comme GitHub.
  - `edit.py` : remplacement exact qui garde les fins de ligne CRLF (`PYTHONPATH` vers ce dossier). Jamais de `\n` ni de `\\` dans un heredoc : utiliser Edit pour ces lignes.
  - `itNN-test.mjs` : un test par itération (51 à 57).
  - Le dépôt contient la partie commune : `tests/e2e/lib.mjs` et `tests/e2e/helpers.mjs` (`s.palette`, `s.run`, `s.focusPane`, `c.eval`, `c.key`, `c.insert`, `c.mouse`, `c.shot`, `c.waitFor`).
  - **Ce dossier peut être effacé** (redémarrage, nettoyage). S’il a disparu, le recréer à partir de cette description.
- **Règles de sûreté des tests**, à respecter absolument :
  - `CLAUDE_CONFIG_DIR` vers un dossier jetable.
  - Les dossiers des faux binaires dans `PATH_PREFIX`, séparés par `;`, avant de taper `claude`, `gh` ou `glab` dans un pane de test.
  - Aucune écriture sur un vrai GitHub ou GitLab.
  - Ne jamais lancer `C:\Program Files\Tily\Tily.exe`.
  - Ne jamais pousser sur `main` ni `develop`.
- **Les captures d’écran** ont révélé des défauts que les contrôles textuels laissaient passer : ligne cachée sous un panneau, groupe absent du panneau des workspaces, Atelier resté ouvert sur une reprise.
- **Une relecture indépendante par un sous-agent** (itération 37) a trouvé 12 défauts, tous corrigés.
- **Avant de commiter** : `pnpm lint`, `pnpm build` (qui lance `tsc -b`) et `dotnet test Tily.slnx`. Messages de commit avec gitmoji, en français, suffixés `(#266)`.

## Ce qui n’a pas fonctionné

- **Générer du C#, du TS ou du JS par `node -e` ou un heredoc** : les `\\` et `\n` se perdent régulièrement. Résultat : du code cassé, ou des fichiers créés à un chemin littéral faux. Utiliser les outils Edit et Write. Edit exige une lecture préalable du fichier (Read) dans la session ; un `cat` ou un `sed` ne suffit pas.
- **Pièges des tests DevTools**
  - Une expression de `c.waitFor` doit renvoyer un booléen. Un élément DOM provoque « Object reference chain is too long » ; ajouter `!!`.
  - La classe CSS `uppercase` change `innerText` : comparer sans tenir compte de la casse.
  - `SCRATCH` désigne déjà le dossier `e2e` : ne pas lui rajouter `\e2e`.
- **Pièges de l’application, déjà contournés dans le code**
  - L’aperçu n’est monté qu’avec les vues Fichiers et Recherche.
  - Le chargement d’un dépôt dans la vue Git efface une révélation de commit en attente ; d’où `goToCommitWhenReady`.
  - Le premier groupe de lot était créé vide, et la validation de session le supprimait ; il est maintenant créé avec le premier workspace.
- **Tests instables** : le nettoyage de `GitSandbox` échouait parfois sur un dossier encore tenu par un processus. Corrigé à l’itération 49 par des essais répétés.
- **Jamais vérifié avec les vrais outils** :
  - les `--allowedTools` du relecteur et du planificateur avec un vrai Claude ;
  - la forme d’un `ExitPlanMode` approuvé ;
  - les mutations de discussions et `pr checks` sur un vrai `gh` ou `glab` ;
  - « Closes #n » dans l’application ;
  - la construction et les tests par un vrai Claude dans le worktree d’essai.

## Prochaines étapes

1. **Virage sans terminal** : essai de lot à vérifier de bout en bout (non couvert par it75) ; revue et tours encore pensés pour un Claude en terminal à relire (« Rejoindre Claude », « Prévenir Claude ») ; faire tester par l’utilisateur avec son vrai `claude`.
2. **Bêta 3 (Équipe)**
   - É14 Premier lancement.
   - É15 Configuration d’équipe et confiance.
   - Installeur signé (winget a été retiré de `develop`).
   - Compagnons de chantier et succès 3.0.
3. **Vérifier avec les vrais outils** les points listés plus haut, plus : `gh pr merge --auto` sur une PR déjà fusionnable, la revue GitHub publiée, les notes GitLab positionnées (`old_line` d’un contexte), `gh issue close` sur une issue déjà close, sur un dépôt jetable, avant une bêta publique.
4. **Publier** : un push sur `develop` publie désormais une bêta automatiquement (`.github/workflows/beta.yml`). Fusion dans `develop` **uniquement avec l’accord explicite de l’utilisateur**.

Décidé par l’utilisateur le 4 décembre 2026 : la case « Approuver le dossier de l’Atelier dans Claude Code » reste cochée par défaut.

**Avant de coder** : lire `CLAUDE.md`, `docs/BACKEND_ARCHITECTURE.md`, `docs/FRONTEND_ARCHITECTURE.md`, `docs/TESTING.md`, les modules de `~/.claude/modules/` et `ATELIER_LOG.md`.

**Règles du code** : pas de commentaires, messages d’erreur en français, `pnpm`, fichiers de moins de 400 lignes, gestionnaires nommés, jetons `tily-*`. La spécification se met à jour dans le même changement et décrit l’application au présent.

**Commande à donner à l’utilisateur pour tester à la main** (PowerShell) :

```powershell
pnpm --dir D:\Projets\Tily\web build
$env:TILY_DATA_DIR = "$env:TEMP\tily-Tily"; dotnet run --project D:\Projets\Tily\src\Tily.Host
```
