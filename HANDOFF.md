# Document de Passation

## Objectif

Livrer Tily 3.0 « L’atelier d’agents » : faire de Tily l’endroit où l’on confie une tâche à Claude Code, où on lui montre ce qu’on voit, où on relit son travail et où on le livre, sans copier-coller.

- Issue unique : **#266** (`MaximeRazafinjato/tily`).
- Branche : **`feat/266-atelier`**, poussée, non fusionnée.
- Worktree : **`D:\Projects\Perso\Worktrees\dock-terminal-266-atelier`**.
- Plan fonctionnel (15 écrans É1 à É15, 5 bêtas) : `.claude/plans/tily-3.0-atelier-plan-fonctionnel.html`, versionné.
- État détaillé de l’implémentation : **`ATELIER_LOG.md`** à la racine du worktree, une entrée par itération avec ce qui a été fait, comment c’est vérifié et ce qui reste. **À lire en premier.**

Le travail s’est fait en boucle autonome (`/loop Itère jusqu'à que l'atelier soit parfait`). L’utilisateur a demandé l’arrêt après l’itération 50.

## Progression actuelle

50 itérations, toutes vérifiées dans une instance isolée et poussées. Dernier commit : `3bf1e83`.

- **Lint, build et tests** passent : 1515 tests xUnit.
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

**É3b (Livrer) : presque terminée** (itérations 49 et 50)

- **« Terminées »** : une tâche dont on supprime le worktree y est archivée, avec « Reprendre la conversation » (`claude --resume`), « Ouvrir la MR » et « Oublier ».
- **Discussions de MR/PR** : « Répondre » et « Résoudre », par une mutation GraphQL avec `gh`, par `glab api` avec GitLab.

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

## Ce qui a fonctionné

- **Tester chaque itération dans une instance isolée de Tily**, jamais dans celle de l’utilisateur :
  - lancer le build (`src/Tily.Host/bin/Debug/net10.0-windows10.0.26100.0/win-x64/Tily.exe`), après avoir copié `web/dist` dans `wwwroot` ;
  - données isolées par `TILY_DATA_DIR`, et `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=<port>` ;
  - piloter l’interface par le protocole DevTools, puis capturer l’écran.
- **Le banc de test** vit dans le scratchpad de la session :
  `C:\Users\maxim\AppData\Local\Temp\claude\b0e68bb0e5e954ce\7f80b3e7-433f-4a7c-a884-5957af2aab04\scratchpad\e2e`
  - `tily.mjs` : `startTily(nom, port, { prepare, extraEnv })`, `writeAgent` (simule un état d’agent, avec `transcript` pour donner un `sessionId`), `readLog`, `paneIds`.
  - `mcp-client.mjs` : client MCP stdio vers `tily-mcp.exe`.
  - `fake-claude-task.mjs` et `bin\claude.cmd` : faux `claude`, qui journalise ses arguments, son dossier et ce qu’on lui tape.
  - `..\fakegh` : faux `gh` en .NET, publié dans `bin-gh\gh.exe`. Variables : `FAKE_GH_LOG`, `FAKE_GH_STATE` (état des réponses et résolutions de discussions), `FAKE_GH_NO_PR`.
  - `itNN-test.mjs` : un test par itération.
  - Le dépôt contient la partie commune : `tests/e2e/lib.mjs` et `tests/e2e/helpers.mjs` (`s.palette`, `s.run`, `s.focusPane`, `c.eval`, `c.key`, `c.insert`, `c.mouse`, `c.shot`, `c.waitFor`).
  - **Ce dossier peut être effacé** (redémarrage, nettoyage). S’il a disparu, recréer le faux `claude` et le faux `gh` à partir de cette description.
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

1. **Question en attente de l’utilisateur** : la case « Approuver le dossier de l’Atelier dans Claude Code » doit-elle rester cochée par défaut ? Elle l’est aujourd’hui.
2. **Fin de l’É3b**
   - « Fusionner quand tout est vert » : `gh pr merge --auto` ou `glab mr merge --when-pipeline-succeeds`, en option et seulement si le projet l’autorise.
   - « Clore l’issue » dans le nettoyage.
   - Pour les lots : l’option « démarrer la suite sans me demander ».
3. **É12, relire la MR d’un collègue** : la même revue, avec les fils de discussion, GitLab d’abord.
4. **Bêta 3 (Équipe)**
   - É14 Premier lancement.
   - É15 Configuration d’équipe et confiance.
   - winget et installeur signé.
   - Compagnons de chantier et succès 3.0.
5. **Vérifier avec les vrais outils** les points listés plus haut, sur un dépôt jetable, avant une bêta publique.
6. **Publier** : fusion dans `develop` puis bêta `3.0.0-beta.n` par `scripts/build-installer.cmd beta …`, **uniquement avec l’accord explicite de l’utilisateur**.

**Avant de coder** : lire `CLAUDE.md`, `docs/BACKEND_ARCHITECTURE.md`, `docs/FRONTEND_ARCHITECTURE.md`, `docs/TESTING.md`, les modules de `~/.claude/modules/` et `ATELIER_LOG.md`.

**Règles du code** : pas de commentaires, messages d’erreur en français, `pnpm`, fichiers de moins de 400 lignes, gestionnaires nommés, jetons `tily-*`. La spécification se met à jour dans le même changement et décrit l’application au présent.

**Commande à donner à l’utilisateur pour tester à la main** (PowerShell) :

```powershell
pnpm --dir D:\Projects\Perso\Worktrees\dock-terminal-266-atelier\web build
$env:TILY_DATA_DIR = "$env:TEMP\tily-dock-terminal-266-atelier"; dotnet run --project D:\Projects\Perso\Worktrees\dock-terminal-266-atelier\src\Tily.Host
```
