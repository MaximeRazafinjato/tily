# Architecture frontend (web/)

Application React 19 + TypeScript construite par Vite, stylée avec Tailwind 4, état géré par Zustand. Elle tourne dans la WebView2 de chaque fenêtre de l'hôte (principale ou détachée) et porte toute l'interface : arborescence des workspaces, onglets, splits, terminaux xterm.js, Leader et palette. Chaque pane navigateur a sa propre WebView2, que l'hôte pose sur le rectangle du pane.

## Structure

Une section par dossier de `web/src` : rôle, invariants et choix non évidents. Le détail des composants, libellés, raccourcis et menus se lit dans le code et dans la spec.

### `main.tsx` et `App.tsx`

`main.tsx` importe `index.css` et monte `App` en `StrictMode`, qui monte deux fois en développement : chaque boucle ou abonnement démarré par `App` rend sa fonction d'arrêt.

`App` est l'unique aiguillage des messages de l'hôte : un `bridge.on` par type, qui confie le message à la fonction `receive…` de son dossier. Il démarre les boucles et notifieurs (`startAppearanceProjects`, `startAttentionNotifier`, `startExternalDrops`, `startStatusLog`, `startDeferredPreviews`, `startBrowserLayer`, `startCompanions`, `startTextAutosave`), puis envoie `app.ready`.

- À `app.hello`, il applique la couleur reçue, retient le rôle de la fenêtre (`windowStore`), configure les modules et injecte le texte de la session précédente ; il ne charge la session qu'une fois la police de symboles Nerd Font chargée, puis applique les transferts reçus entre-temps. Une fenêtre détachée part d'une session vide et ne lance ni sauvegarde ni autosave.
- Une réponse numérotée va d'abord à son écouteur (`dispatchReply`) : `browser.reply` et `worktrees.*`, dont `worktrees.done` et `worktrees.failed` vont aussi à l'interface. `terminal.activityResult` va à `paneActivity` s'il porte un numéro attendu, sinon à `closeGuard`. `dialog.picked` est routé par champ : formulaire de worktree, dépôt d'un projet, dossier choisi par « Parcourir… » d'« Ouvrir un projet », dossier d'un clonage, sinon Paramètres (`hostStore.pickedPath`).
- À chaque nouvelle session, il détruit les terminaux et les vues navigateur des panes disparus, oublie l'historique des notes des workspaces disparus, puis sauvegarde (voir « Flux »).

### `src/model/`

Modèle pur, sans React ni DOM : session, panes navigateur, bornes de la taille du texte, motif de la recherche dans les terminaux.

- La session est le miroir du modèle C# : l'hôte la valide (`SessionValidator`) avant de l'écrire et refuse une session invalide (`session.saveFailed`). Un champ nouveau se déclare des deux côtés.
- Les helpers d'arbre ne mutent rien et rendent le même nœud quand rien ne change, ce qui préserve le partage structurel de `sessionStore`.
- Un onglet ou un pane créé par un agent porte `owner`, le pane de cet agent ; `disownTab` le retire d'une copie.
- L'onglet porte l'ouverture et la vue du panneau de droite (`explorer`, `panel`) ; le workspace sa note, reprise par l'onglet fermé qui était son dernier ; la session les largeurs et la disposition du graphe Git. Ratios, largeurs et tailles sont bornés par le modèle ; `FAVORITES_MAX` reprend la limite de l'hôte.
- `searchPattern` rend `null` pour une expression régulière invalide.
- `workspaceGroups.ts` : groupes de workspaces (`session.groups`, `workspace.group`). Les workspaces d'un groupe se suivent dans `session.workspaces`, qui porte seul l'ordre des groupes. `settleGroups`, appliqué par `sessionStore` après chaque mutation, sort un workspace d'un groupe inconnu, regroupe les membres séparés à la place du premier, retire les groupes vides et déplie le groupe du workspace qui devient actif, sans rien écrire quand tout est en ordre. `workspaceBlocks` découpe la liste en blocs pour le panneau et la bande de l'en-tête.
- `workspaceFilter.ts` : filtre du panneau des workspaces, par `filterSearchItems` de la palette sur les noms, les notes, les dossiers et les branches des panes ; rend les éléments trouvés, les workspaces et onglets affichés et les parents affichés pour le contexte seulement (`context`), et `firstFilterTarget`, le premier résultat dans l'ordre du panneau.
- `workspaceTree.ts` : ordre alphabétique du panneau (groupes, puis workspaces sans groupe ; `Intl.Collator` français, sans casse ni accents, numérique) et `workspaceTreeUnfolded`, vrai dès qu'un groupe ou un workspace visible est déplié.

### `src/bridge/`

`bridge.ts` envoie et reçoit par `window.chrome.webview` ; `sendWithFiles` joint des fichiers déposés. `messages.ts` et les fichiers par domaine (`windowMessages.ts`, `appearanceMessages.ts`, `achievementMessages.ts`, `seasonMessages.ts`, `browserMessages.ts`, `cloneMessages.ts`, `forgeMessages.ts`, `gitMessages.ts`, `mcpMessages.ts`, `previewMessages.ts`, `statusLogMessages.ts`, `updateMessages.ts`, `worktreeMessages.ts`) sont le miroir du contrat C# décrit dans `docs/BACKEND_ARCHITECTURE.md` : un message se change des deux côtés à la fois.

`requestListeners.ts` tire des numéros de requête à partir de 1 000 000 (`newAgentRequest`), pour ne jamais croiser les numéros propres à chaque store, et associe à chacun un écouteur de réponse. Il sert au serveur MCP et à l'interface : création et suppression de worktree par le formulaire, `browser.snapshot` et toute commande de `requestBrowser`. L'annulation d'une suppression de worktree est signalée à son écouteur (`CANCELLED_REPLY`).

### `src/store/`

Stores Zustand. Seule la session est persistée.

- `sessionStore` : la session et toutes ses mutations, écrites sur un brouillon Immer. Seuls les objets modifiés changent d'identité et une mutation sans effet rend la même session : ni rendu ni sauvegarde. `change` applique une mutation donnée (serveur MCP) ; `browserPanes.ts`, `paneMoves.ts`, `workspaceGroups.ts` (groupes : création, appartenance, déplacements d'un workspace ou d'un groupe entier, repli, note) et `workspaceTree.ts` (tri alphabétique, repli de tout le panneau) portent des mutations du brouillon. Un onglet dupliqué n'appartient à aucun agent.
- Reçu de l'hôte : `hostStore` (shells, projets, contextes Git par pane, réglages, statut, Leader, « Non enregistré »), `appearanceStore` (thème, préréglages, projet et couleur de projet par dossier, cible de la fenêtre « Couleur »), `shortcutStore`, `agentStore`, `statusLogStore`, `browserStore`, `updateStore`, `seasonStore` (état de la saison de Noël : `season.state` et `app.hello`).
- Fenêtre : `windowStore` (fenêtre détachée ou non, workspaces de la fenêtre principale pour « Rattacher », onglets détachés pour la confirmation de fermeture).
- Garde-robe des compagnons : `wardrobeStore` (compagnon ciblé, catégorie, cosmétique essayé), `achievementStore` (statistiques et succès reçus, notifications de déblocage).
- Interface : `uiStore` (renommages et leur origine, dont celui d'un groupe, note de groupe à déplier, texte du filtre du panneau, palette, sélecteur de projets et Paramètres mutuellement exclusifs, glisser et ses cibles, pane agrandi, confirmation de fermeture), `paneStore`, `pasteStore`, `claudeSendStore`, `reviewStore`, `taskStore`, `commandStore`, `terminalSearchStore` (texte et options partagés par la barre d'un pane et la recherche globale).
- Fonctions : `explorerStore`, `gitStore`, `forgeStore`, `mergeRequestFormStore`, `worktreeStore`, `cloneStore`, `previewStore`, `projectOpenStore`, `filePickerStore`, `commitPickerStore`, `tabMergePickerStore`, `mcpConsentStore`.

Invariants :

- Une requête numérotée garde son numéro dans son store ; une réponse dépassée est ignorée. `hostStore.setContext` et `forgeStore` ignorent un résultat inchangé, pour ne rien redessiner.
- `paneStore` : `markAlive`, appelé à chaque `terminal.cwd`, efface un échec ou une fin du shell mais garde un dossier disparu jusqu'au choix de l'utilisateur, car à la restauration le shell démarré dans le dossier personnel signale aussitôt ce dossier. Un dossier disparu ignoré reste ignoré pour ce pane.
- `agentStore` : états remplacés à chaque `agent.states`, mais un état inchangé garde son objet et une liste inchangée laisse le store intact, pour que seul le `PaneView` dont l'agent change se redessine ; un acquittement masque la carte d'attention jusqu'au prochain changement d'état du pane.
- Toute fenêtre modale tenue par un store est comptée par `AppShell` (voir `components/`).

### `src/terminal/`

Terminaux et cycle de vie des panes (section 7 de la spec).

`terminalRegistry` garde une instance xterm.js par pane, hors React, pour survivre aux changements d'onglet et aux remontages.

- Le terminal naît au premier attachement de son `TerminalPane`, qui envoie `terminal.create` : un pane jamais affiché n'a ni instance ni processus. `restart` renvoie `terminal.create` sur la même instance. Un pane déplacé vers un autre onglet garde son terminal sous le même identifiant.
- L'effet d'attachement de `TerminalPane` dépend de l'identifiant du pane, pas de l'objet, pour qu'une mutation de session ne relance ni attachement ni `fit()`.
- `terminal.output` s'écrit directement dans l'instance, sans React ; des acquittements (`terminal.ack`) régulent le flux.
- Rendu WebGL, repli DOM (xterm.js 6 n'a pas de rendu canvas). Au plus 14 contextes WebGL, Chromium retirant le plus ancien au-delà de 16, dont 4 pour des terminaux cachés : à chaque affichage d'un terminal, les terminaux cachés au-delà des 4 affichés le plus récemment rendent le leur (atlas de glyphes et textures du processus GPU) et le retrouvent à leur prochain affichage, jamais un terminal visible. Après une perte de contexte, le terminal passe en DOM et WebGL est retenté à son prochain affichage.
- `exportTerminal` attend la fin des écritures en cours puis sérialise tout le terminal (historique, écran alternatif, modes) avec sa taille ; `adopt` crée dans la fenêtre qui reçoit l'instance déjà démarrée, à la taille d'origine, y écrit ce texte et n'enverra jamais `terminal.create` ; `release` libère une instance sans `terminal.close`.
- `runAtStart` retient une commande envoyée une seule fois avec le premier `terminal.create` du pane : `claude` et l'installation d'un worktree créé, commande de démarrage d'un outil MCP.
- URL, hyperliens OSC 8 et chemins de fichiers (`fileLinks.ts`) ne s'ouvrent qu'au Ctrl + clic, le clic simple restant à la sélection. Tous les schémas passent à l'hôte, qui les valide et signale un refus.

Persistance du texte (`textPersistence.ts`) :

- L'historique au-dessus de la zone visible ne change pas : il est sérialisé une seule fois, en morceaux bornés par des repères xterm.js, pendant les temps morts (`requestIdleCallback`). Ce cache est vidé au redimensionnement et au changement de buffer ; le buffer alternatif est toujours sérialisé en entier.
- Le texte des onglets fermés reste en mémoire, hors du store ; après un échec d'écriture, `markTextSaveFailed` fait tout renvoyer.
- `prime` réinjecte le texte suivi d'un séparateur (onglet rouvert, session restaurée) avant de lancer un nouveau processus ; aucune commande n'est rejouée.

Suivi des commandes (`commandOutput.ts`, `commandNotices.ts`) :

- Le shell intégré annonce exécution, fin et invite par `OSC 6973`, son dossier par `OSC 7` ; un shell sans ces séquences reste non suivi.
- Un repère xterm.js est posé à l'Entrée qui lance une commande. ConPTY sous Windows 10 transmet les séquences OSC avant d'avoir dessiné la fin de la sortie : le repère de fin suit le curseur après l'invite jusqu'à la première frappe, et la plage n'est validée qu'à l'annonce `done`.
- Ces repères servent la copie de la sortie de la dernière commande, Alt + PgUp / PgDn (`scrollToCommand`) et le serveur MCP (`commandTracking`, `nextOutputRow`, `onCommandFinished`).
- Une commande longue finie hors de l'onglet affiché est signalée sur son onglet et son workspace (`commandStore`), à défaut d'état d'agent.
- `commandSticky.ts` : en-tête collant, un élément ajouté à `terminal.element` et mis à jour une fois par image au défilement, au redimensionnement et au début ou à la fin d'une commande. `commandAtTop` (`commandOutput.ts`) donne la dernière commande dont la ligne est en haut ou au-dessus du haut de la vue (commandes retenues et commande en cours), son état et les lignes des commandes voisines ; rien en bas du terminal ni dans le tampon alternatif.
- `commandBlocks.ts` : à chaque commande terminée, une décoration xterm.js de toute la largeur sur la ligne de la commande (`commandRow`), transparente aux clics, porte le point de résultat, ses actions au survol et, pour la dernière commande en échec, la pastille « Envoyer l'erreur à Claude » (`sendFinishedCommandToClaude`). La largeur est remise à 100 % à chaque rendu, ce qui suit les redimensionnements ; `anchor: 'right'` plaçait l'élément à gauche.

Fermetures et dépôts :

- Toute fermeture passe par `requestClose` (`closeGuard.ts`), qui demande `terminal.activity` à l'hôte et ne confirme que si un programme tourne ; `app.closing` et Alt + F4 aussi. Fermer la fenêtre principale ou installer une mise à jour confirme aussi dès qu'une fenêtre détachée est ouverte, en listant ses onglets (`detachedTabsToClose`) ; dans une fenêtre détachée, la confirmation s'intitule « Fermer cette fenêtre ? » et rien n'est sauvegardé. Fermer garde le texte pour la réouverture (`tabLifecycle.ts`) ; les fermetures du serveur MCP le gardent aussi sans repasser par `closeGuard`.
- `externalDrop.ts` : des fichiers venus de Windows partent en objets joints de `terminal.drop`, une ligne de l'arbre des fichiers dans `terminal.dropPath` ; l'hôte protège le chemin selon le shell. Un glisser de l'arbre n'est accepté que si sa valeur commence par un jeton aléatoire tiré au chargement de la page (`treeDragValue`) : Chromium transporte aussi les types personnalisés venus d'autres applications, et `dragend` arrive dès le début d'un glisser dans la WebView2, il ne peut pas servir de repère. Un pane recouvert par un message refuse le dépôt, pour ne rien taper dans un terminal masqué ; tout autre dépôt de fichiers ou de liens est refusé, sinon Chromium l'ouvrirait dans une nouvelle fenêtre.

Autres modules :

- `terminalActions.ts` : `focusPane` vise le bouton par défaut du message qui recouvre le pane, sinon son terminal ; tout retour de focus vers un pane passe par lui. `joinPane` acquitte l'état de l'agent, sélectionne workspace, onglet et pane, et masque le graphe Git s'il recouvre les terminaux. Un collage de plusieurs lignes demande confirmation quand le programme n'a pas activé le collage délimité.
- `contextActions.ts` agit sur le dossier réel du pane et relit son contexte Git à chaque `terminal.cwd`, donc après chaque commande ; `gitSummary` n'invente jamais de valeur.
- `paneSearch.ts` charge `@xterm/addon-search` à la première recherche d'un terminal, hors `terminalRegistry` ; `globalSearch.ts` relève les lignes des terminaux créés à l'ouverture de la recherche globale.
- `paneZoom.ts` n'agrandit que le pane actif d'un onglet d'au moins deux panes : `SplitView` ne rend que lui, les autres terminaux restant dans `terminalRegistry`. Le zoom cesse dès que le pane actif ou l'onglet change.
- `paneLifecycle.ts` : relance, dossier de repli, changement de shell ou abandon du signalement ; aucun repli silencieux.
- `tabMerge.ts` : fusion d'un onglet dans un autre, à côté d'un pane (`insertBeside`, `moveTabInto` de `paneMoves.ts`) ; `tabMergeTargets` liste les cibles, deux par onglet (côte à côte, en dessous), pour le menu d'onglet, la palette et `TabMergePicker`. Les terminaux suivent leurs panes sans être recréés.

### `src/keyboard/`

Raccourcis (section 8 de la spec). L'enum `Command` partage ses identifiants avec `ShortcutCatalog` côté hôte. Les combinaisons en vigueur viennent de l'hôte (`app.hello`, `settings.result`) dans `shortcutStore` ; leurs valeurs par défaut sont dans `ShortcutCatalog` et la spec.

- Une seule fonction `runCommand`, déclenchée par le Leader puis une touche ou par un raccourci direct.
- Tout est intercepté dans xterm.js (`attachCustomKeyEventHandler`), jamais par l'hôte. Hors d'un terminal, `handleDocumentShortcut`, écouté par `AppShell`, applique les mêmes raccourcis directs, sauf dans un champ, un menu, un dialogue, sous une fenêtre modale ou quand un composant a déjà traité la touche.
- Pendant le Leader, `handleLeaderKeyCapture`, en phase de capture sur le document, traite la touche suivante avant tout composant. Échap annule ; une touche sans commande ou un second Leader rend la frappe au terminal (Ctrl + Espace atteint ainsi PSReadLine). Leader puis un chiffre de 1 à 8 sélectionne cet onglet du workspace actif, 9 le dernier (`selectTabNumber`), sans réglage.
- Les événements en cours de composition IME passent toujours au terminal.
- Dans un terminal : Ctrl + C copie s'il y a une sélection, sinon interrompt ; Ctrl + V colle toujours ; Maj + Entrée et Ctrl + Entrée envoient Échap + Entrée quand un agent est connu dans le pane ; Alt + PgUp / PgDn passent à la commande précédente ou suivante, sauf sur l'écran alternatif, où la touche va au programme.
- Un composant qui traite lui-même un raccourci de l'application (vue Git, graphe, arbre des fichiers) le reconnaît par `isCommandShortcut(event, Command…)`, jamais par une combinaison écrite en dur : les raccourcis personnalisés s'y appliquent aussi.
- Les flèches (directes ou après Leader) changent de pane d'après les rectangles DOM (`paneNavigation`).
- `leaderKeyOf` (`keyChords.ts`) fait le même calcul que le script injecté dans les pages des panes navigateur.
- `shortcutRules.ts` reprend les règles de l'hôte pour signaler aussitôt une combinaison réservée dans Paramètres ; l'hôte reste juge.
- `terminalKeyUsages.ts` : usages connus d'une combinaison dans les panes (PowerShell, Claude Code, bash, fzf), pour l'avertissement de Paramètres ; information d'affichage seulement, l'hôte n'en tient pas compte.
- `typeAhead.ts` : recherche par premières lettres, sans casse ni accents, de l'arbre des fichiers.

### `src/palette/`

Palette de commandes (section 8 de la spec), sans React. `paletteItems.ts` construit la liste : en tête une entrée « Rejoindre » par pane en attente d'un agent, de l'attente la plus ancienne à la plus récente, puis commandes, onglets fermés restaurables et navigation vers chaque workspace, onglet et pane. `searchFilter.ts` filtre pour la palette et tous les sélecteurs fondés sur `SearchDialog`.

- Recherche par mots, sans casse ni accents, `/` et `\` confondus ; chaque mot doit correspondre ; tri par score, l'ordre de la liste départageant. Le libellé compte plus que l'indice (`searchText` : chemin complet, SHA) ; une faute de frappe ou des initiales trouvent encore le libellé.
- Les favoris (`session.favorites`) sont des identifiants stables de commandes : ni les entrées « Rejoindre » ni les onglets fermés, dont l'identifiant ne dure pas, ne portent d'étoile. `toggleFavoriteCommand` retire d'abord les favoris orphelins, puis refuse un favori au-delà de `FAVORITES_MAX`, car l'hôte refuserait la session.
- L'indice d'un pane porte sa branche Git, pour le retrouver par le nom de sa branche.

### `src/components/`

Un composant par fichier, à plat, préfixé par domaine : `Git*`, `MergeRequest*`, `Worktree*`, `Settings*` et `*SettingsSection`, `Workspace*` et `Header*`, `File*`, `Browser*`, `Pane*`, `Split*`, `Tab*`, `Agent*`, `Update*`. Les `.ts` du dossier portent classes partagées (`*Styles.ts`), hooks (`use*.ts`), gestes de glisser et gestionnaires stables. Briques communes : `ActionMenu` et `FloatingMenu`, `SearchDialog`, `Tooltip` et `InfoTip`, `Icon`, `Spinner`, `TruncatedName`, `InlineNameEditor`, `SidebarResizer` et `SplitResizer`.

- `AppShell` est la racine : il monte panneaux, fenêtres, menus, infobulle et barre de statut, écoute le clavier sur le document et compte les fenêtres modales (`confirmationOpen`). Il ne s'abonne qu'aux valeurs qu'il affiche (`useShallow`), lit les actions par `getState()` et définit hors du composant les gestionnaires transmis aux composants mémoïsés.
- Les composants mémoïsés (`PaneView`, `WorkspaceItem`, `FileTreeRow`, `GitGraphRow`…) reçoivent des objets de gestionnaires stables (`WorkspacePanelActions`, `HeaderWorkspaceActions`, `FileTreeHandlers`, `GitGraphRowHandlers`) qui lisent les stores au moment de l'appel.
- Fenêtre modale : `role="dialog"` ou `role="alertdialog"`, `keepTabInside` (`focusTrap.ts`) en `onKeyDown`, comptage dans `confirmationOpen`, qui bloque les raccourcis du document. Le piège de Tab compte comme étape une zone qui défile sans rien de focalisable, comme Chromium, pour que le focus ne parte jamais vers un terminal masqué qui garderait Tab. Ces rôles figent aussi les panes navigateur (voir `browser/`).
- Confirmation : le bouton de confirmation a le focus, Entrée confirme, Échap, « Annuler » ou un clic hors de la boîte annule. Une demande venue d'un agent (accord MCP, suppression de worktree) met le focus sur le refus et n'active la confirmation qu'après un court délai, pour qu'une frappe destinée ailleurs n'accorde rien.
- `SearchDialog` est la boîte commune de la palette et des sélecteurs (projets, dépôts, worktrees, fichiers, commits). Son `lastItem` reste en dernier quelle que soit la recherche (« Parcourir… » d'« Ouvrir un projet ») ; son `action` facultative pose un bouton icône dans le champ de recherche (« Cloner un dépôt » d'« Ouvrir un projet »). La recherche dans tous les terminaux (`TerminalSearchDialog`) est à part et partage seulement `SearchOptionToggles` avec la barre de recherche d'un pane.
- Un menu se ferme avant d'exécuter son entrée et rend le focus à son origine. Après une fenêtre, un renommage ou le repli d'un panneau, le focus revient au pane actif par `focusPane`.
- Le focus qui entre dans un pane inactif le rend actif : la saisie et le pane actif ne divergent jamais. Tant qu'un message (`PaneOverlay`) recouvre un pane, le terminal sort de l'ordre de Tab ; le bouton par défaut du message prend le focus, « Ignorer » pour un dossier disparu car le shell y tourne encore. Juste après une prise de focus automatique venue du terminal, Entrée et Espace sont annulés (`ACTIVATION_GUARD_MS`), pour qu'une frappe partie vers le terminal n'active pas le bouton ; un pane inactif qui réapparaît ne vole jamais le focus.
- Un seul `Tooltip`, monté par `AppShell`, affiche le texte de `data-tip` en position fixe, jamais tronqué ; sans `data-tip`, un texte coupé par `truncate` montre son texte complet au survol. Jamais d'attribut `title`.
- Listes longues virtualisées par `useVirtualRows` (graphe et diff Git).
- Onglets, workspaces et panes (par leur en-tête, `paneDrag.ts` : seul dans son onglet, un pane se glisse comme l'onglet ; sinon `movePaneBeside`, `movePaneToTabAt` de `paneMoves.ts` ou `detachPane`) se glissent par événements pointeur (`pointerDrag.ts`, `tabDrag.ts`, `workspaceDrag.ts`, cible par `elementFromPoint` sur des attributs `data-drop-*` et `data-workspace-*`) ; les instances xterm.js suivent leurs panes sans être recréées. Hors de ces cibles, un onglet glissé vise le pane sous le pointeur (`data-pane-id`, hors panes de l'onglet glissé) et son bord le plus proche (`uiStore.paneDropTarget`), que `PaneDropIndicator` surligne en position fixe sans capter le pointeur ; survoler un autre onglet (`data-drop-tab`) l'affiche après 600 ms. Seule une ligne de l'arbre glissée vers un pane utilise le glisser-déposer HTML5.

### `src/panel/`

`rightPanel.ts` : panneau de droite à quatre vues (Fichiers, Git, Notes, Tâche), sans onglets ; ouverture et vue appartiennent à l'onglet, largeur à la session.

- `togglePanelView(vue, focus)` ouvre le panneau sur la vue demandée, passe d'une autre vue à celle-ci, ou ferme le panneau si cette vue était déjà affichée, puis donne le focus à la vue ou le rend au terminal. `openPanelView` ouvre sans jamais fermer (Ctrl + clic sur la branche d'un pane, recherche d'un commit).
- Ouvrir la vue Git rouvre toujours le graphe, qui recouvre les terminaux de l'onglet et prend le focus.
- `revealInFileTree` et `showFileChanges` réessaient jusqu'au chargement de la ligne ou d'un état Git frais, annulés par un compteur de génération ; le premier ne prend le focus que s'il est libre ou déjà dans l'arbre. `showFileChanges` compare les chemins à partir de `displayRoot`, racine vue du dossier suivi, pour rester juste sous une jonction ou un lecteur `subst`.

### `src/window/`

Fenêtres détachées (section 5 de la spec, « Fenêtres détachées »). L'hôte possède les terminaux et choisit la fenêtre de destination ; le web choisit quoi déplacer et l'insère.

- `windowTransfer.ts` : détacher ou rattacher un onglet ou un workspace. Le dernier onglet d'un workspace emmène le workspace entier ; un onglet seul part dans une copie de son workspace (même identifiant et nom) dont la note est liée (`linkedNote`) quand elle vient de la fenêtre principale. Ordre : `terminal.hold`, sérialisation des terminaux, `window.transfer`, puis, si l'hôte répond `done`, `release` des instances et retrait de la session (`takeTab`, `takeWorkspace` de `store/windowTransfers.ts`), sans `terminal.close` ni onglet fermé. Un glisser relâché hors de la fenêtre (`isOutsideWindow`) transfère « au curseur ».
- `windowReceive.ts` : adopte les terminaux, calcule la cible au point de dépôt avec les mêmes fonctions que le glisser (onglet, côté d'un pane, place dans le panneau), insère les workspaces (`insertTransfer` : un workspace de même identifiant reçoit les onglets et la note, sauf une note liée, abandonnée ; un workspace nouveau perd `linkedNote` dans la fenêtre principale, sa note redevenant modifiable), applique la cible par les déplacements existants, envoie `terminal.adopted` et rejoint le pane reçu.
- Note liée : en lecture seule (`setWorkspaceNote` l'ignore, un déplacement ne la fusionne pas), recopiée depuis `windowStore.mainWorkspaces` à chaque envoi de la fenêtre principale (`syncLinkedNotes`) ; `LinkedNoteBanner` explique pourquoi et envoie `window.showMainNote`, qui affiche la note dans la fenêtre principale (`window.showNote`).
- `windowDrag.ts` : pendant un glisser hors de la fenêtre, `trackOutsideDrag` envoie `window.dragMove` puis `window.dragEnd` ; la fenêtre survolée surligne la cible reçue par `window.dragOver` avec les indicateurs habituels, sous un glisser fictif (`EXTERNAL_DRAG_ID`) qui fige aussi ses panes navigateur ; `transferDropAt` calcule la même cible au survol et au dépôt. `TransferDragGhost` affiche, dans la fenêtre, l'étiquette qui suit le pointeur et le bandeau d'aide.
- `windowSync.ts` : la fenêtre principale envoie ses workspaces avec leur note (`window.workspaces`) ; une fenêtre détachée envoie ses onglets (`window.summary`) et demande sa fermeture quand son dernier workspace en sort.
- Fenêtre détachée : `runCommand` et la palette écartent les Paramètres et les préférences, l'en-tête affiche « Fenêtre détachée » à la place des Paramètres et de la mise à jour, le titre se termine par « (fenêtre détachée) ».

### `src/groups/`

`workspaceGroupActions.ts` (section 4 de la spec, « Groupes de workspaces ») : actions sur les groupes appelées par le panneau, la bande, les menus et la palette, par `sessionStore.change` et les mutations de `store/workspaceGroups.ts`. Renommer un groupe affiche le panneau s'il est masqué ; « Notes du groupe » active un workspace du groupe puis donne le focus à `[data-group-note]`. La fermeture d'un groupe passe par `closeGroupKeepingText` (`tabLifecycle.ts`), une seule confirmation pour tous ses panes. `workspaceFilterActions.ts` ouvre, modifie et ferme le filtre du panneau (`uiStore.workspaceFilter`, `null` quand le champ est fermé, jamais persisté) et ouvre son premier résultat ; `WorkspaceTree` le calcule avec les contextes Git de `hostStore`, auxquels il ne s'abonne que pendant un filtre. `workspaceTreeActions.ts` trie le panneau et replie ou déplie tout, depuis la seconde barre de l'en-tête du panneau (`WorkspaceTree`, affichée tant qu'Alt seul est maintenu, `useAltHeld`), la palette et leurs commandes.

- Glisser (`workspaceDrag.ts`) : la cible est calculée sur les lignes `data-drop-row` (workspaces, intertitres `group:<id>`) et sur l'ordre de la session, pour viser aussi les workspaces d'un groupe replié ; elle porte le workspace devant lequel insérer, le groupe d'arrivée et la ligne à surligner (`line`), transmis tels quels aux autres fenêtres. Un intertitre glissé (`draggingGroupId`, qui fige aussi les panes navigateur) ne vise que les limites de groupes.

### `src/notes/`

`noteEditing.ts` : saisie, annulation et envoi au terminal partagés par la note du workspace et celle de son groupe (`GroupNote`, au-dessus dans la vue Notes). `noteHistory.ts` : historique d'annulation de la note de chaque workspace ou groupe, par identifiant, hors React. Chromium perd celui du champ dès qu'il est démonté (onglet sans la vue Notes, panneau fermé) ou que React remplace sa valeur (changement de workspace) : Ctrl + Z, Ctrl + Y et Ctrl + Maj + Z de `WorkspaceNotes` ne lui parviennent donc jamais.

- Un pas ne garde que la position, le texte retiré et le texte inséré, calculés autour du curseur ; au plus 200 pas par workspace.
- Comme dans Chromium, une frappe continue (`inputType` de saisie, de saut de ligne ou d'effacement au clavier, sans déplacement du curseur ni perte du focus) forme un seul pas ; collage, couper ou dépôt forment chacun le leur.
- Une valeur qui ne correspond plus à l'historique (note fusionnée par un déplacement d'onglet) le fait repartir de zéro.
- Annuler sélectionne le texte rétabli, rétablir place le curseur après le texte réinséré ; `WorkspaceNotes` retire puis rend ensuite le focus au champ, pour que Chromium fasse défiler jusqu'à la sélection, ce que `setSelectionRange` ne fait pas.

### `src/explorer/`

Vue Fichiers et sélecteur de fichiers du projet (section 3 de la spec), sans React.

- `fileTree.ts` aplatit l'arbre visible en lignes et rend les dossiers à surveiller : la racine, dossier du pane actif, et chaque dossier déplié visible. `files.watch` ne part que si cette liste change ; `FileExplorer` envoie une liste vide au démontage.
- Après une création ou un renommage, le focus rejoint la ligne seulement si personne d'autre ne l'a pris.
- Un clic ou Entrée sur un fichier prévisualisable ouvre l'aperçu ; un double-clic ou Entrée ouvre dans l'éditeur un fichier sans aperçu. L'hôte décide quels fichiers ont un aperçu.
- `gitMarks.ts` indexe les marques Git par chemin en minuscules ; chaque dossier ancêtre d'une modification, jusqu'à la racine du dépôt, porte une marque.
- `projectFileActions.ts` : « Ouvrir un fichier du projet… » (`files.search`), fichiers modifiés puis derniers choisis en tête.

### `src/preview/`

Aperçu et édition des fichiers, dans un tiroir posé sur la zone des terminaux avec la vue Fichiers (section 3 de la spec).

- Un aperçu par onglet : au changement d'onglet affiché (`startTabPreviews`), celui de l'onglet quitté, brouillon compris, passe dans `previewStore.parked`, puis celui de l'onglet affiché en revient et l'hôte le relit (`preview.open`), sinon `preview.close`. Une entrée disparaît avec son onglet ; un enregistrement terminé après le départ de l'onglet met à jour son entrée.
- `receivePreview` n'accepte que le fichier affiché. Les liens ne naviguent jamais : une ancre défile localement, tout autre lien part à l'hôte (`preview.follow`).
- `preview.requested` (page HTML ouverte par Claude Code dans un pane) s'affiche si l'onglet de ce pane est affiché, sans prendre le focus ; sinon elle attend (`previewStore.deferred`, une par onglet) que l'onglet soit affiché. Aucun changement d'onglet automatique.
- `renderPreview.ts` assainit le Markdown rendu par DOMPurify et réécrit les images relatives vers l'adresse servie par l'hôte. Une page HTML tourne dans une iframe `sandbox="allow-scripts allow-popups allow-modals allow-forms"` avec `allow="clipboard-write"` : origine opaque, ses scripts n'ont aucun accès à Tily ni au contenu du presse-papiers, et jamais `allow-same-origin`, qui leur permettrait de lire les fichiers servis par l'hôte.
- `previewEdit.ts` : le brouillon part du texte lu, fins de ligne ramenées à LF, et de la `version` de l'hôte. `guardEdits` demande confirmation avant de fermer, d'ouvrir un autre fichier (`preview.requested` compris) ou de quitter l'édition avec des modifications. Un rechargement d'une autre version remplace un brouillon non modifié, sinon le garde et affiche le conflit.
- `LazyFilePreview` charge le tiroir, marked, highlight.js et DOMPurify dans leur propre fichier JavaScript au premier aperçu ; CodeMirror (`editorSetup.ts`) se charge avec `TextEditor` à la première édition. highlight.js et ses langages ajoutés (PowerShell, batch) vivent dans `syntaxHighlighter.ts`, fichier JavaScript à part que partagent l’aperçu et le diff Git.

### `src/git/`

Vue Git (section 10 de la spec), sans React. Toute opération s'exécute dans l'hôte ; le web choisit, confirme et affiche.

- `gitRequests.ts` : `git.watch` part seulement quand le dossier change. Chaque lecture porte un numéro et `gitStore` ignore les réponses dépassées ; un changement de dépôt remet l'état à zéro. `revealCommit` charge des pages jusqu'à trouver le commit, avec un plafond. `retryOnFailure` / `takeRetry` changent un échec codé (`notMerged`, `conflictMarkers`) en confirmation, puis en demande confirmée.
- `gitRefActions.ts` : merge, rebase, cherry-pick, revert (`revertCommit`), checkout, reset, branches, tags, stash, saisies en place. `gitMenus.ts`, `gitChangeMenu.ts`, `gitGraphActions.ts`, `gitRefSelection.ts` : menus et sélections multiples ; une suppression groupée passe par une seule confirmation.
- `gitDiffActions.ts` envoie `git.stageLines`, `git.unstageLines` ou `git.discardLines` avec l'empreinte du diff : l'hôte refuse si le fichier a changé, et la sélection est vidée quand l'empreinte change. `gitDiffText.ts` copie le patch brut reçu de l'hôte (« Copier le diff »), refusé avec sa raison pour un diff tronqué ou hors UTF-8. `gitDiffHighlight.ts` charge highlight.js au premier diff affiché, choisit le langage par l'extension (alias de highlight.js, plus les fichiers de projet XML et de configuration INI), colore chaque chunk d'un seul tenant par version (contexte et lignes supprimées, puis contexte et lignes ajoutées) et redécoupe le HTML en lignes en refermant et rouvrant les `span` à chaque saut de ligne ; `useDiffHighlight` le recalcule à chaque nouveau diff, rechargé à chaque changement du dépôt, d'où un plafond de 256 Ko, moitié de celui de l'aperçu.
- `gitDrag.ts` : glisser d'une branche par événements pointeur sur `data-git-drop-*` ; une cible n'est acceptée que si le menu de dépôt (`dropMenu`) a une entrée : Merge / Rebase quand l'une des deux branches est la branche courante et qu'aucune opération n'est en cours, création d'une MR/PR quand la cible existe sur `origin` sous un autre nom que la source.
- `gitReceivers.ts` : un état ou `git.changed` recharge le diff affiché ; quand le fichier affiché quitte son groupe, le volet passe au fichier suivant de ce groupe dans l'ordre de l'état précédent, la sélection de la liste le suit, et il se ferme si le groupe est vide ; des conflits ramènent à la ligne WIP ; `git.done`, `git.failed` et `git.pushRejected` terminent l'opération en cours (`gitBusy.ts`).
- `gitFocus.ts` : `takeFocusFromCoveredTerminals`, appelé par `AppShell` à chaque affichage du graphe, donne le focus au graphe s'il était resté sur la page ou sur un terminal recouvert. `requestDiffFocus` rend le focus au diff du fichier suivant, une fois sa réponse reçue, quand il était dans le diff du fichier quitté.
- Résolveur de conflits : `gitConflictActions.ts` ouvre un fichier en conflit (`git.conflict`, numéroté), garde les choix non enregistrés (`guardConflictEdits`, aussi avant d'ouvrir un diff depuis la liste), enregistre (`git.resolveText`, confirmation sur `fileChanged` ou `conflictMarkers` par `retryOnFailure`, qui reçoit le code) ou garde une version (`git.takeSide`) ; quand le fichier affiché n'est plus en conflit, il passe au conflit suivant dans l'ordre de l'état précédent, sinon ferme le volet. `conflictLayout.ts` construit les trois documents (chaque ligne finie par un saut de ligne) et leurs bornes de blocs ; `conflictMerge.ts`, chargé à part avec CodeMirror par `GitConflictMerge` (courante et entrante en haut, résultat en dessous), crée les trois `EditorView` et porte les raccourcis. `conflictPicks.ts` (modèle pur) tient les lignes cochées de chaque bloc, par version dans l'ordre où chaque version a été cochée ; une version sans ligne peut être cochée seule. `conflictResult.ts` suit dans le résultat les bornes de chaque bloc à travers les modifications (une saisie à la limite d'un conflit y entre), son état résolu et ses lignes cochées, avec `invertedEffects` pour que Ctrl + Z défasse aussi un choix ; un choix réécrit tout le bloc à partir des lignes cochées. `conflictPickGutter.ts` dessine la case de chaque ligne en conflit des deux versions. `conflictHighlight.ts` colore par highlight.js, comme le diff (mêmes langages, même plafond de taille), les fichiers sans langage CodeMirror ; le résultat est recoloré peu après chaque modification. `conflictGaps.ts` aligne courante et entrante par des widgets de bloc de hauteur exacte (en-tête de chaque conflit avec sa case, bourrage jusqu'à la plus haute des deux versions du bloc) : hauteur de ligne fixe et pas de retour à la ligne, sinon l'alignement se perd. `conflictScroll.ts` synchronise le défilement par bloc : le centre de la vue qui défile est ramené à la même proportion du même bloc dans les autres, dont les hauteurs de blocs sont calculées sans lire le DOM.
- `commitSearch.ts` : la recherche d'un commit (`CommitPicker`) ouvre la vue Git puis appelle `revealCommit`.
- `gitStore` garde aussi le brouillon du message de commit par dépôt (`drafts`) et le dépôt du commit en cours (`committing`).

### `src/forge/`

MR/PR GitHub et GitLab (section 10 de la spec). Toute la logique d'hébergeur reste dans l'hôte (`gh`, `glab`).

- `mergeRequestActions.ts` : seule la dernière réponse de liste compte. Les MR/PR d'une branche (`forge.branch`) sont demandées à chaque contexte Git d'un pane, donc après chaque commande ; l'hôte garde la réponse en cache.
- `mergeRequestFormActions.ts` : une comparaison ne remplace titre et description que s'ils n'ont pas été modifiés à la main, et jamais en modification. « Enregistrer » n'agit qu'après un changement ou avec un push demandé ; fermer une MR/PR demande un second clic. Après une création ou une modification, pastilles et liste sont relues de force ; un échec reste dans le formulaire, ou va dans la barre de statut s'il a été fermé.
- `mergeRequestMenu.ts` : le menu se ferme avant d'agir et le focus revient à l'élément d'origine, que le formulaire retient à son tour.

### `src/worktree/`

Worktrees natifs (section 10 de la spec). Création, suppression et effacement s'exécutent dans l'hôte ; le web tient le formulaire, la confirmation et les panes.

- L'hôte exécute les opérations une à une, dans l'ordre d'envoi. Chacune porte un numéro tiré de `requestListeners` et reste dans `worktreeStore.tasks` jusqu'à son bilan ; les opérations du serveur MCP entrent dans la même file.
- `worktrees.create` ne part que quand le plan à jour (`worktrees.plan`, redemandé à chaque modification) donne un dossier sans erreur.
- `openCreatedWorktree`, comme `openOwnedWorktree` pour le serveur MCP, confie à `runAtStart` la commande `claude` reçue de l'hôte (avec le premier message) dans le pane du workspace créé, puis l'installation dans le même pane ou, avec Claude, dans un pane en dessous ; le pane de Claude reste actif.
- Suppression : une seule case « Fermer ces onglets et panes » pour tous les panes concernés ; à la confirmation, `requestClose` porte sur ces panes, qui se ferment (onglet entier quand tous ses panes sont dans le worktree), puis `worktrees.remove` part. Un refus de l'hôte rouvre la confirmation avec « Réessayer ». L'annulation d'une suppression demandée par le serveur MCP, ici ou dans `closeGuard`, est signalée à `requestListeners`.
- `worktreePaths.ts` compare les dossiers sans casse et rattache les panes à leur worktree d'après `worktreeRoot` des contextes Git.

### `src/capture/`

Capture annotée (spec, « Envoyer à Claude »). Les formes (`captureShapes.ts` : repère, cadre, flèche, texte, masque, avec leur couleur) se dessinent de la même géométrie en SVG dans l'éditeur (`CaptureShapeView`, sur `CaptureSurface` qui gère le glisser et le champ du texte) et sur le canvas de l'image envoyée (`drawShapes`). `captureActions.ts` capture la fenêtre (`capture.window`, après un court délai pour que la palette se ferme), un pane ou l'aperçu (fenêtre recadrée sur le rectangle de l'élément, `cropPicture`) ; l'éditeur garde l'image et ses formes dans un état local avec une pile d'annulation qui couvre formes et recadrages. La surface empêche la sélection de texte à l'appui, sans quoi un second glisser partait en glisser-déposer natif (`pointercancel`). `captureActions.ts` capture un pane (navigateur : `browser.screenshot` de sa page ; terminal : `capture.window` puis recadrage sur le rectangle du pane, à l'échelle de l'image), ouvre `CaptureEditor` (`useCaptureStore`), compose l'image et ses formes sur un canvas pour « Copier l'image » (`ClipboardItem`) ou pour l'enregistrer (`capture.save`) avant d'ouvrir « Envoyer à Claude » avec la pastille `Capture`. `captureShapes.ts` (pur) donne aussi les notes numérotées des repères ; `CaptureSurface` trace les formes en SVG au-dessus de l'image (coordonnées de l'image, quelle que soit sa taille affichée).

### `src/atelier/`

Écran Atelier et missions (section 11 de la spec, « Écran Atelier : missions d'agents »). Une mission est un workspace de la session marqué `mission` ; `workspaceBlocks` l'écarte du panneau des workspaces, de la bande de l'en-tête et du filtre. Son onglet porte les panes des agents, le chef d'abord, chacun nommé par `pane.label`.

- `missionActions.ts` : l'écran (`atelierStore`) retient le workspace à rendre en revenant aux terminaux ; « Nouvelle mission » demande à l'hôte le dossier, la commande `claude` et la consigne (`atelier.create`, réponse par `requestListeners`), ajoute le workspace de la mission sans l'activer, lance le chef par `runAtStart` puis `terminalRegistry.startDetached`, et lui remet sa consigne par `awaitReadyClaude` (`deliverPrompt`).
- `terminalRegistry.startDetached` crée l'instance xterm.js hors du DOM, à 120 × 32, et envoie `terminal.create` aussitôt ; `attach` l'ouvre au premier affichage, et le redimensionnement suit.
- `AtelierScreen` remplace, pendant l'écran, le panneau des workspaces, la zone des terminaux et le panneau de droite (démontés comme à un changement d'onglet, les terminaux restant dans `terminalRegistry`) ; `AppShell` lui passe le rendu des panes d'une mission (`SplitView`, mêmes gestionnaires). `model/missions.ts` (pur) tire l'état d'une mission de ses agents et range ses panes en grille.
- `joinPane` (rejoindre un agent en attente, toasts, palette) ouvre l'écran Atelier sur la mission quand le pane en fait partie, et revient aux terminaux sinon.
- `claude/claudeSessions.ts` : `trackClaudeSessions` (abonnement à `useAgentStore`, monté par `App`) retient dans `pane.claudeSession` l'identifiant de session de tout pane où Claude tourne, et l'efface quand Claude s'y ferme pendant que Tily tourne, sauf dans une mission ; `ResumeClaudeButton` (en-tête du pane, hors mission, sans agent) relance par `atelier.claudeResume` puis `launchInPane`, ou oublie la conversation.
- `missionLifecycle.ts` : « Arrêter » envoie Ctrl + C toutes les 300 ms (six fois au plus) tant que le pane a un agent, le premier pouvant seulement interrompre un tour ; « Reprendre » demande à l'hôte la commande de chaque pane sans Claude (`atelier.resume`) et la tape dans son shell (`launchInPane` : précédée d'un Ctrl + C seulement si une commande y tourne encore, comme le « Terminate batch job » d'un `claude.cmd`, car un Ctrl + C pendant le chargement du profil ferme PowerShell), ou la lance au démarrage d'un terminal pas encore ouvert ; « Fermer… » passe par `closeWorkspaceKeepingText` avec son propre titre. Une mission tourne tant qu'un de ses panes a un agent, ou a été lancé il y a moins d'une minute (`missionLaunches.ts`, pour ne pas proposer « Reprendre » avant que Claude ne se signale).
- L'écran Atelier monte sa propre `LazyFilePreview` : l'aperçu de la zone des terminaux n'est pas rendu pendant l'écran. `AtelierMissionList` met les missions en tête de la vue d'ensemble.
- « Nouvelle mission » demande à l'hôte le dossier de l'Atelier et son approbation par Claude Code (`atelier.root`, `atelierStore.root`) ; s'il ne l'est pas, le dialogue affiche la case `trustRoot` (cochée par défaut) et `startMission` envoie `atelier.trust` avant de créer la mission. Il redemande aussi les réglages (`settings.get`) pour afficher l'avertissement du serveur MCP d'après `settingsSnapshot.mcp`.
- `missionRuns.ts` : `atelier.due` (échéance) et « Nouvelle exécution » appellent `runMissionAgain`, qui enregistre `lastRunUtc` avant tout (l'hôte ne renvoie pas la même échéance), saute une mission qui tourne, ferme les panes des agents, ramène l'onglet au seul chef, efface `doneAtUtc` et `summary`, puis lance le chef par `launchInPane` (partagé avec la reprise) et lui remet la consigne de `atelier.rerun`. `changeRecurrence` (éditeur `MissionScheduleEditor`, champs partagés `MissionRecurrenceFields`) repart de l'heure du changement. Libellés et conversions de récurrence dans `model/missions.ts`.

### `src/task/agentTurns.ts`

`trackAgentTurns` (abonnement à `useAgentStore`, monté par `App`) ouvre un tour (`turns.begin`) quand un pane d'un workspace de tâche passe « au travail », et le ferme (`turns.end`, avec le dernier texte de Claude) à la fin de son tour, à son erreur ou quand Claude disparaît ; une attente au milieu du tour ne le coupe pas. `useTurnsStore` garde les tours par dossier, rechargés sur `turns.changed` ; `TaskTurns` les affiche dans la vue Tâche, avec « Diff du tour » (`openTurnReview` : la revue garde le tour dans `useReviewStore.turn` et l'offre comme quatrième portée), la confirmation d'« Annuler ce tour… » et « Prévenir Claude » (`typeToClaude`).

### `src/task/`

Tâches et Atelier (section 11 de la spec, « Tâches et Atelier »). La tâche vit dans la session (`workspace.task`, validée par l'hôte) ; `model/tasks.ts` (pur) tire son statut de l'état de son Claude (`agentStore`) et de son âge, la range dans un groupe de l'Atelier et calcule la branche d'un titre.

- MR d'une tâche : `taskMergeRequestDescription` (`model/tasks.ts`, pur) compose la description (brief, tours terminés non annulés, « Closes #n ») ; `openMergeRequestForm` reçoit un `MergeRequestPreset` qui marque titre et description comme modifiés, ce que le chargement du formulaire respecte.
- Feu vert : `model/greenLight.ts` (pur) fait les points et la ligne de synthèse à partir de l'état de la revue (`review.status`, `taskGreenLight.ts`), de la MR et de la CI que `TaskChecks` dépose dans `useChecksStore` ; `TaskGreenLight` les affiche et se relit chaque minute et à la fermeture de la revue.
- `capture/taskCaptures.ts` et `TaskCaptures` : `sendCapture` garde la capture dans la tâche du pane d'origine (`keepCaptureWithTask`) ; les vignettes viennent de `capture.read` (mises en cache par nom) ; un clic rouvre l'éditeur sur l'image, ✕ la retire de la tâche.
- `taskChecks.ts` et `TaskChecks` : CI de la MR ouverte d'une tâche (`forge.checks`, relue chaque minute), et « Envoyer le job à Claude » (`forge.checkLog`, pastille `CiJob` ouverte vers le Claude de la tâche). `bridge/askForge.ts` attend la réponse d'une commande de forge et rejette son `error`.
- `taskTemplates.ts` et `TaskTemplatePicker` : modèles du dépôt (`atelier.templates`) et `pickTaskTemplate`. Le brouillon garde sa source (`TaskSource` : texte, issue, modèle), l'issue retenue (`issue`, seul lien gardé par la tâche) et le modèle choisi.
- `taskQueue.ts` : `agentsAtWork` (tâches dont le Claude travaille ou attend, plus les démarrages, directs ou depuis la file, tant que leur Claude ne travaille pas, dix minutes au plus ; le pane « Relecteur » n'est jamais le Claude d'une tâche ni la source de ses tours), `agentLimit` (réglages, demandés au démarrage), `queueTaskDraft`, `pumpTaskQueue` (au changement d'état des agents et toutes les 30 s) qui démarre la première tâche sans focus (`launchTask(draft, false)` : terminaux lancés par `startDetached`, brief remis par `typeToClaude`) ; `TaskQueueList` dans l'Atelier.
- `taskIssues.ts` : issues de la forge pour « Nouvelle tâche » (`forge.issues`), affichées par `TaskIssuePicker` (recherche différée, « assignées à moi ») ; `pickTaskIssue` remplit le brouillon (titre, brief avec le lien, `branchOfIssue` si la branche n'a pas été modifiée). `taskStore.draft.fromIssue` choisit le mode, `issue` l'issue retenue.
- `taskActions.ts` : le dialogue (`taskStore`, `NewTaskDialog`) part du dépôt du pane actif (`worktrees.sources`) ; « Démarrer » demande le plan, puis crée le worktree par la même file que le formulaire (`queueWorktreeTask`, `worktrees.create` avec Claude, sans premier message en ligne de commande). À `worktrees.created`, le workspace de la tâche est ajouté et affiché, `claude` (avec `--permission-mode plan` pour « Plan d'abord ») et l'installation partent par `runAtStart`, puis le brief est collé et envoyé par `awaitReadyClaude` (`claudeLaunch.ts`, délai de quinze minutes pour laisser répondre à l'écran de confiance) et `submitPrompt`.
- `TaskPanel` (vue « Tâche ») : statut tiré de `model/tasks.ts` avec une horloge de 30 s pour la fin de la préparation, MR/PR de la branche par `forge.branch` avec les fusionnées (`taskBranchKey` dans `forgeStore`, distincte des pastilles), « Nettoyer… » par `requestWorktreeRemoval`, actions de l’Atelier ; `adoptWorkspaceAsTask` fait d’un workspace une tâche depuis le contexte Git de son pane actif.
- `atelierActions.ts` et `AtelierView` : vue par-dessus les terminaux, exclusive avec la revue ; rejoindre le pane de Claude ou ouvrir la revue de la tâche ferme l'Atelier.

### `src/review/`

Revue de branche (section 10 de la spec, « Revue de branche »). L'hôte lit la branche, prend l'instantané et garde les fichiers vus ; le web affiche et navigue.

- `reviewActions.ts` : la commande ouvre ou ferme la revue du dossier du pane actif (`reviewStore`). Les résumés et les diffs ont chacun leur compteur de requêtes (les diffs à partir de 500 000, pour qu'un `review.failed` vise sans ambiguïté l'un ou l'autre) ; une réponse dépassée est ignorée. Un résumé qui change d'objets comparés recharge le diff affiché, un « vu » non.
- `ReviewView`, monté dans la zone des terminaux comme le tiroir du diff Git, prend le focus à l'ouverture et traite J, K, V, C, Ctrl + Entrée et Échap hors d'un champ. `ReviewDiffView` reprend le rendu virtualisé et la coloration du diff Git, avec la gouttière des remarques et le choix de lignes par numéro de la nouvelle version (`reviewStore.lines`, ancre et curseur).
- `reviewerActions.ts` : « Faire relire par Claude » demande la commande et la consigne à l'hôte (`review.reviewer`), ouvre l'onglet « Relecteur » dans le workspace du pane d'origine sans l'activer (`change`), lance Claude (`runAtStart`, `startDetached`) puis lui remet la consigne (`deliverPrompt`) ; un relecteur existant reçoit la consigne à nouveau, ou est relancé (`launchInPane`). Les suggestions s'affichent dans `ReviewRemarkCard` (« Garder » : `resendReviewComment`, « Écarter » : `deleteReviewComment`).
- `reviewCommentActions.ts` : brouillon en cours (`reviewStore.composer`), ajout, modification et suppression par l'hôte. L'envoi demande le message à l'hôte (`review.compose`) puis ouvre « Envoyer à Claude » avec une pastille `PieceKind.Review` qui porte les remarques et l'arbre ; `claudeSendActions` n'envoie `review.sent` qu'une fois le texte remis, rend le focus à la revue après « Envoyer » et la ferme avant de rejoindre Claude après « Insérer ». `ReviewRemarkCard` affiche le statut et le sort calculés par l'hôte (réponse de Claude comprise) et envoie « Résoudre », « Rouvrir » et « Renvoyer » ; `review.changed` relit une revue ouverte sur le même dépôt.

### `src/clone/`

Clonage d'un dépôt (section 9 de la spec, « Cloner un dépôt »). L'hôte valide l'adresse, calcule le dossier et clone ; le web tient le formulaire et ouvre le dépôt.

- À l'ouverture, le presse-papiers est lu par `navigator.clipboard` et envoyé à l'hôte (`clone.suggest`) : seule une adresse qu'il reconnaît remplit le champ, et seulement s'il est encore vide ; aucun autre texte n'est affiché.
- `clone.start` ne part que quand le plan à jour (`clone.plan`, redemandé à chaque modification) donne un dossier sans erreur. Chaque clonage reste dans `cloneStore.tasks` jusqu'à son bilan ; fermer le formulaire détache ses clonages, qui ouvrent le dépôt à la fin sans rouvrir le formulaire.
- La progression (`clone.progress`) va dans `cloneStore.progress`, affiché par `StatusBar`, jamais dans `hostStore.status`, pour ne pas remplir le journal.
- `openClonedRepository` ouvre un workspace, ou un onglet du workspace actif, et confie `claude` et l'installation à `startInPane` de `worktreeActions.ts`, comme pour un worktree créé.

### `src/project/`

`projectOpenActions.ts` (section 9 de la spec) : un worktree s'ouvre tel quel ; un projet demande `projects.repositories` et s'ouvre aussitôt s'il n'a qu'un candidat, sinon le sélecteur passe au choix du dépôt (`projectOpenStore`). Un dossier choisi par « Parcourir… » suit le même chemin qu'un projet de la liste.

### `src/browser/`

Panes navigateur (section 6 de la spec). Un `Pane` de type `PaneKind.Browser` garde `url` et `viewport` en plus du dossier et du shell du pane d'où il a été ouvert. Sa page vit dans une WebView2 posée par l'hôte ; le web ne rend que l'en-tête et un corps vide (`BrowserPaneView`, à la place de `PaneView`, corps `[data-browser-body]`).

- `browserLayer.ts` : tant que la session contient un pane navigateur, une boucle envoie `browser.attach` à la première apparition d'un corps, `browser.bounds` quand son rectangle change, `visible: false` quand il quitte le DOM. Elle tourne à chaque image (`requestAnimationFrame`) tant qu'un corps est affiché, sinon toutes les 250 ms, et tout changement de `sessionStore` ou d'`uiStore` la relance aussitôt ; sans pane navigateur, rien ne tourne. Un pane navigateur compte comme démarré dès qu'il a été affiché ; `disposeMissingBrowsers` ferme la vue des panes sortis de la session.
- La WebView2 de la page n'est pas transparente : rien de l'interface ne peut s'afficher par-dessus. Quand un `role` `menu`, `dialog` ou `alertdialog` est ouvert, qu'un onglet ou un workspace est glissé (`uiStore.draggingTabId`, `draggingWorkspaceId`, pour que le pane reçoive le pointeur, l'indicateur de dépôt et l'étiquette du glisser), qu'une infobulle (`role="tooltip"`) chevauche le pane ou qu'un élément recouvre l'un des 16 points échantillonnés, la page est figée : capture `browser.snapshot` affichée dans le corps, vue masquée une fois l'image chargée, puis réaffichée à la fin. Un élément flottant nouveau doit porter l'un de ces rôles ou couvrir un point échantillonné.
- `restoreBrowserFocus` rend le focus à la page du pane actif après un raccourci renvoyé par la page ou la fin du Leader, si rien d'autre ne l'a pris. `browser.key` passe par `handleForwardedKey` (`browserKeys.ts`).
- `requestBrowser` (`browserRequests.ts`) numérote une commande `browser.*` et attend son `browser.reply`, avec un délai.
- `browserErrors.ts` lit les erreurs du chargement courant (`browser.console` au niveau erreur, `browser.network` en échec) pour `BrowserErrorsPanel`, ouvert par le compteur de l'en-tête, et en fait la pastille `BrowserErrors` d'« Envoyer à Claude ». Le panneau est du HTML au-dessus de la page : `isCovered` le détecte et le calque affiche la capture de la page à la place de sa WebView2.
- `browserPointer.ts` : le bouton « Pointer un élément » de l'en-tête bascule le pointage (`browser.point`, un seul pane à la fois, `usePointerStore`) ; `browser.pointed` ouvre « Envoyer à Claude » depuis ce pane avec la pastille `Element`.

### `src/appearance/`

`appearanceActions.ts` (section 3 de la spec, « Couleurs ») : aucun calcul de couleur côté web. `receiveAppearance` pose les tokens `--color-tily-*` reçus sur `<html>` et le thème du terminal. `startAppearanceProjects` envoie `appearance.projects` quand l'ensemble des dossiers des panes actifs des workspaces change. Les couleurs de workspace et d'onglet sont des mutations de session ; celle d'un projet est appliquée tout de suite dans `appearanceStore` et part à l'hôte après une courte pause, pour ne pas écrire `appearance.json` à chaque mouvement du sélecteur. Elles ne font que surligner un nom (`TruncatedName`, `highlightStyle.ts`, `useWorkspaceHighlight`) : un onglet n'hérite pas de son workspace.

### `src/ambiance/`

Ambiance (section 3 de la spec, « Ambiance ») : l'hôte valide les réglages, le web les affiche.

- `appearanceStore` garde l'ambiance enregistrée. `startAmbiance` l'applique : `data-ambiance` et `--tily-ambiance-veil` sur `<html>` tant que le fond est affiché, seules les surfaces marquées `data-surface` (`paper`, `panel`, `tab`) devenant translucides (`index.css`), jamais menus ni dialogues ; `data-ambiance-terminal` rend transparents les panes (`terminal`) dont xterm.js (`allowTransparency`) peint le fond du thème avec le voile (`terminalThemeOf`) ; police des terminaux (`setFontFamily`) ; accent animé (`accentAnimation.ts`), qui rend à l'arrêt les tokens de l'hôte. Le thème des terminaux ne passe que par `startAmbiance`.
- `AmbianceLayer` dessine un fond : CSS généré par `gradientStyle.ts` sur `::before` et `::after`, keyframes nommées par calque ; canvas 2D (`particleRenderer.ts`) ou WebGL (`shaderRenderer.ts`, sources dans `shaderSources.ts`) qui relisent les réglages à chaque image et suivent `shouldRender` (images par seconde, pause hors focus). Un contexte WebGL rendu est libéré (`WEBGL_lose_context`), car Chromium en limite le nombre avec les terminaux.
- `AmbientBackground`, premier enfant d'`AppShell` (contexte d'empilement `isolate`), est le calque de l'application : `fixed`, `-z-10`, sans `role` et en `pointer-events-none`, il ne fige pas les panes navigateur. `AmbiancePreview` est la miniature de Paramètres : une fausse fenêtre de 1280 × 720 réduite par `transform`, avec son propre calque, qui suit le brouillon.
- Effets d'alerte (`alerts/`) : `attentionNotifier` appelle `playAgentAlert` aux mêmes transitions que `attention.raise`. Les effets vivent dans un calque créé à la volée dans `body`, en `pointer-events: none` et sans rôle, et se retirent à la fin de leur animation ; secousse et glitch animent `#root`.
- Image ou vidéo : le fichier choisi (`dialog.pick`, cible `media`) part à l'hôte (`appearance.importMedia`), qui le copie et renvoie son nom (`appearance.mediaImported`, routé vers Paramètres comme un chemin choisi) ; il est servi par `https://tily.ambiance/`.
- Fonds d'hiver (`winterScenes.ts`, `CanvasKind.Winter` d'`AmbianceLayer`, dessin dans `paperScenes.ts`) : papier découpé avec lueurs, sans couleurs réglables ; le décor fixe est peint une fois dans un canvas hors écran (à chaque redimensionnement), puis seuls la neige, l'aurore et les passants sont redessinés, à 24 images par seconde au plus. Village sous la neige (nuit sombre, fenêtres et réverbères lumineux, petits compagnons qui passent) et Aurore et sapins. Effets de Noël (`alerts/winterAlerts.ts`) : pluie de cadeaux, traîneau, papier cadeau et « HO HO HO » pour la fin, clochettes et rafale de flocons pour l'attente ; les grelots sont synthétisés par Web Audio. `AmbianceAlertFields` ne propose un effet que pour l'état qu'il accepte.
- Un preset est reconnu par l'égalité de son dégradé ; les presets intégrés viennent de l'hôte avec le catalogue d'apparence.

### `src/companions/`

Compagnons d'agents (section 3 de la spec, « Ambiance »), sans React. `startCompanions`, démarré par `App`, monte le calque tant que l'ambiance et `companions.enabled` sont actifs : un seul canvas 2D `fixed`, sans rôle et en `pointer-events: none`, ajouté à la racine d'`AppShell` (`data-companion-host`, contexte d'empilement `isolate`) au z-index 15 : au-dessus des panes, sous les tiroirs, les notifications, les menus et les dialogues, qui le recouvrent sans le masquer, et sous le calque des alertes. Tant qu'un menu ou un dialogue est ouvert, compagnons, balle et bulle ne réagissent plus au pointeur (`overlayOpen`). `elementFromPoint` l'ignore : il ne fige jamais les panes navigateur.

- `blobModel.ts` : monde (compagnons, particules, surfaces, pointeur, bulle de rangement), états (`BlobMood`) et formes (`BlobShape`, tirée de l'identifiant du pane). `blobPhysics.ts` : sauts, ressort d'écrasement, chute et atterrissage sur la première surface croisée. `blobRenderer.ts` : contour ondulé d'un polygone arrondi, yeux, bulle d'outil, étincelles.
- Surfaces : tout élément `data-perch` (barre de statut, zone des panes sous les onglets, ligne de chaque workspace dans l'arbre), relu toutes les 400 ms, sauf quand son haut sort de l'élément `data-perch-viewport` qui le contient (liste défilante des workspaces), plus le bas de la fenêtre si aucune surface ne le borde ; un compagnon passé sous la plus basse surface y remonte ; la bulle de rangement se place en bas de l'élément `data-basket` (la liste des workspaces, au-dessus de l'encart « Activité »), recalée dès que cet élément change de taille (`ResizeObserver`).
- `companionSync.ts` : un compagnon par pane présent dans `agentStore`, un enfant par sous-agent (`subagents`) ; seul un changement d'état de l'agent déclenche une réaction, et un compagnon créé ne fête pas une fin déjà passée. Teinte de la couleur du projet du pane, sinon tirée de son identifiant.
- `companionPointer.ts` écoute `pointerdown` en capture sur le document et n'intercepte que le pointeur posé sur un compagnon ou sur la bulle : tout le reste atteint l'interface. Un clic sans déplacement rejoint le pane (`joinPane`). Le compagnon survolé (`hovered`) est le seul à afficher sa bulle (nom de l'onglet, numéroté « #n » parmi les panes d'agents de l'onglet, et outil), sauf le « ? » d'une attente, toujours visible ; faute de place au-dessus du compagnon, la bulle passe sous ses pieds, et elle reste dans la largeur de la fenêtre.
- `companionSocial.ts` : bousculades entre compagnons d'une même surface, tape dans la main entre agents finis à moins de 3 s d'intervalle, approche ou fuite du pointeur selon sa vitesse, bâillements et sommeil plus rapide de 21 h à 7 h.
- `blobProps.ts` : accessoires et gestes d'un compagnon au travail, selon son outil (`Bash` : clavier dont une touche s'enfonce sous une main ; `Read` : livre feuilleté et lunettes ; `Edit`, `Write` : crayon qui écrit sur une feuille ; `Grep`, `Glob`, `WebSearch`, `WebFetch` : loupe devant l'œil, grossi derrière le verre), dessinés dans le repère du corps. `faceOffset` y oriente le regard selon l'outil (vers le clavier, balayage des lignes, vers la loupe) avant le regard social.
- Caresse : `companionPointer` passe à `petBlob` (`companionSocial.ts`) la distance parcourue par le pointeur sans bouton sur le compagnon survolé ; la jauge `pet` décroît dans `blobPhysics.ts`. Au-delà de `PETTED`, yeux et bouche contents, joues roses, léger aplatissement, cœurs (`ParticleKind.Heart`) et pas de fuite devant le pointeur.
- Cosmétiques (`cosmetics/`) : `cosmeticCatalog.ts` (catégories, identifiants partagés avec l'hôte, tiers commun, rare, légendaire, simple étiquette), dessin en pâte à modeler (`clayShapes.ts`, `hatDrawing.ts`, `faceDrawing.ts`), apparences (`skinDrawing.ts` les répartit entre `claySkins.ts`, `retroSkins.ts` et `realisticSkin.ts` ; chacune peint le corps, et peut redessiner son contour, ses yeux et sa bouche ou un décor derrière lui), traînées et historique des positions (`trailEffects.ts`, particules dans `world.trails`), animations en surcouche de la physique (`animationEffects.ts` : pose, décor, téléportation et vrille qui agissent sur le compagnon), rendu hors écran pour le pixel et les images rémanentes (`offscreenFigure.ts`). `blobFigure.ts` compose corps, visage, accessoires d'outil et cosmétiques ; la tenue vient du projet du pane (`companionSync.ts`), partagée avec les sous-agents.
- Cosmétiques d'événement (`cosmetics/winter/`) : `winterHats.ts` (`WINTER_HATS`), `winterFaces.ts`, `winterSkins.ts` (`WINTER_SKINS`) et `winterTrails.ts` (`WINTER_TRAILS`) complètent les tables des chapeaux, visages, apparences et traînées : `hatDrawing.ts`, `skinDrawing.ts` et `trailEffects.ts` y cherchent en repli tout identifiant absent de leurs propres tables. `winterAnimations.ts` regroupe dans le registre `WINTER_MOTIONS` la pose, le décor derrière et devant (patins, luge, traîneau et son renne, lanterne, boule de neige) et la période éventuelle (`MotionKind.Stay` sur place, `MotionKind.Move` avec le déplacement de la téléportation), que `animationEffects.ts` appelle quand l'animation n'est pas l'une des siennes. Les bonnets de Père Noël et de lutin servent aussi aux compagnons d'hiver.
- Garde-robe : un clic droit sur un compagnon (`companionPointer.ts`) ouvre `wardrobeStore` ; `wardrobeLink.ts` y abonne le monde (`world.focus` : tour en grandissant, halo, essayage, rebond, `wardrobeFocus.ts`), le compagnon ciblé ne bouge plus et ne s'attrape plus. `CompanionWardrobe` (chargé à la demande par `LazyCompanionWardrobe`) est un panneau non modal (`role="region"`) au-dessus du calque et sous les dialogues ; ses vignettes animent un monde miniature (`wardrobePreview.ts`, une seule boucle). Porter appelle `setProjectOutfit` (`appearance.projectOutfit`). L'entrée « Événements » (`wardrobeStore.events`, `CompanionWardrobeEvents`) liste les cosmétiques de `seasonStore` par événement et année, puis par catégorie : un cosmétique verrouillé dit sa case du calendrier ou le traîneau, un cosmétique obtenu sa date ; ils se portent dans leur catégorie comme les autres.
- `companionBall.ts` : balle sortie par un clic droit sur la bulle de rangement, qui en jaillit en grossissant et en fondu, et rétrécit en s'effaçant quand un clic gauche sur la bulle la retire, attrapée et lancée à la souris (rangée si lâchée dans la bulle), rebondissant sur les surfaces. Le compagnon au repos le plus proche, sur la même surface, la rapporte une fois vers le pointeur ; sans contact, elle s'efface en 30 s.
- `goreEffects.ts` (mode gore) : éclaboussures au-delà d'une vitesse d'impact contre un bord ou au sol, secousses comptées sur les inversions de direction du pointeur pendant le glisser ; gouttes et taches plafonnées ; vie de chaque compagnon, entamée par les chocs, les secousses et les tirs, rechargée après un temps sans coup. Cinq clics rapides sur la bulle de rangement en mode gore activent le viseur, non documenté dans la spec : le curseur est masqué, un viseur est dessiné à sa place, chaque clic tire (éclair, étincelles, recul, légère secousse de `#root`), projette le compagnon touché et lui retire un tiers de sa vie ; Échap, cinq nouveaux clics sur la bulle ou l'ouverture d'un menu ou d'un dialogue en sortent. Hors gore et en saison, les cinq clics lancent à la place une bataille de boules de neige de dix secondes (`world.snowFight`) : tous les compagnons posés s'arrêtent et se visent sans limite de distance.
- Chromatiques (`shinyEffects.ts`) : l'hôte tire et marque `shiny` les agents et sous-agents de `agent.states` ; le web décale la teinte (`hueOf`), passe un reflet découpé par le contour du corps (`drawShimmer`), émet des étoiles (`ParticleKind.Twinkle`, freinées en vol par `slowTwinkle`) et, quand un compagnon devient chromatique (`setShiny`), une explosion : onde de choc (`ParticleKind.Nova`), étoile géante, trois vagues d’étoiles et étincelles dorées. `companions.shiny` annonce les rencontres nouvelles dans la barre de statut (`shinyAnnouncement.ts`, un message par rafraîchissement). Le bouton de test des Paramètres arme `shinyDemo.ts`, sans charger le calque ; la boucle fait apparaître le chromatique de démonstration (`demo`, compte à rebours avant son départ) dès qu'aucun menu ni dialogue n'est ouvert. Il n'a pas d'agent : `syncCompanions` ne le retire pas et un clic ne rejoint aucun pane.
- Hiver (`winter/`) : `world.winter` suit `seasonStore` à chaque image. `winterFigure.ts` habille en pâte à modeler (lutin pour un sous-agent, à l'échelle `ELF_SCALE` ; barbe qui pousse avec le contexte et Père Noël à `SANTA_CONTEXT`, bonnet de nuit et bougie la nuit, neige accumulée sur un endormi puis bonhomme de neige, cadeau ouvert à la fin, tasse de chocolat), sans remplacer le chapeau porté sauf pour un lutin ; `winterProps.ts` remplace les accessoires d'outils (`Bash` : cadeau emballé ; `Read` : boule de Noël qui reflète l'œil ; `Edit`, `Write` : mini-sapin décoré ; recherche : hotte fouillée). `winterPhysics.ts` : neige qui tombe au réveil, glissade sur les surfaces gelées et chute sur les fesses, bataille de boules de neige entre compagnons au repos (`world.snowballs`), balle changée en boule de neige qui s'écrase sur le compagnon touché. `winterRender.ts` : flocons, paillettes et vapeur, taches en neige fondue, tombe en bonhomme de neige fondu. `recordStat` envoie `snowballs` à chaque boule lancée et `hotChocolates` à chaque tape dans la main en saison.
- La boucle suit `shouldRender` de l'ambiance (images par seconde, pause hors focus) et n'affiche rien tant qu'un menu ou un dialogue est ouvert.

### `src/achievements/`

`achievementActions.ts` (section 3 de la spec, « Ambiance ») : l'hôte compte, débloque et verrouille ; le web rapporte ce qu'il est seul à voir et affiche.

- `recordStat` envoie `stats.add` pour les gestes des compagnons (caresse au passage du seuil `PETTED`, lancer d'au moins 600 px/s, compagnon rangé, tape dans la main, balle rapportée, explosion du mode gore, le chromatique de démonstration écarté) et pour chaque commande lancée depuis la palette.
- `wearableOutfit` retire d'une tenue les cosmétiques marqués `locked` par l'hôte : `companionSync` habille les compagnons avec, la garde-robe montre la tenue portée avec. `wardrobeActions` ne porte pas un cosmétique verrouillé et recompose la tenue envoyée avec les cosmétiques masqués, pour que retirer ou tout retirer ne les efface pas.
- `announceAchievements` (`achievements.unlocked`) écrit la barre de statut, ajoute une notification par succès (`AchievementToasts`, retirée après 3 s, qui ouvre la section « Stats et Succès ») et arme la célébration (`achievementCelebration.ts`), jouée par la boucle des compagnons dès qu'aucun menu ni dialogue n'est ouvert. Survoler un cosmétique marqué « New » envoie `achievements.seen`.
- `season/seasonActions.ts` reçoit l'état de la saison (`receiveSeason`), envoie l'ouverture d'une case, d'un cadeau et le salut au traîneau, et dit si un cosmétique d'événement est verrouillé : `cosmeticLocked` le consulte pour tout cosmétique qu'aucun succès ne récompense.
- `announceEventAchievements` (`events.unlocked`) annonce les succès d'hiver comme les autres, sans cosmétique ; les notifications portent un nom, un tier et une ligne de détail. `EventAchievementsGroup` les liste par événement et année à la fin de « Stats et Succès », un succès secret non débloqué restant masqué.
- `TilyWrapped` (bilan de l'année) : fenêtre modale en cartes qui défilent seules, chiffre qui compte jusqu'à sa valeur et compagnon habillé, ouverte une fois par saison à partir du 25 décembre (`openWrappedOnce`, mémorisé dans `localStorage`) et par le bouton « Bilan » du calendrier ; la dernière carte se copie en image dans le presse-papiers.
- `achievementFilters.ts` filtre les succès de la section « Stats et Succès » par état et par rareté, les groupe par rareté et place en tête les plus avancés, puis les débloqués du plus récent au plus ancien ; les filtres restent un état local du composant.

### `src/season/`

Saison de Noël (section 3 de la spec, « Ambiance ») : l'hôte décide des dates, des cases ouvrables, des passages du traîneau et de leurs cadeaux ; le web affiche et rapporte.

- `seasonStore` : état reçu (`season.state`, aussi dans `app.hello`), ouverture du calendrier, dernière case ouverte, traîneau en vol et cadeau posé (repris de `pendingGift` au démarrage). `seasonActions.ts` reçoit `season.doorOpened`, `season.sleigh` et `season.giftReceived` et écrit la barre de statut.
- `StatusBar` affiche « J-n » avant Noël et l'icône du calendrier, avec un point tant que la case du jour est fermée. `SeasonLayers`, monté par `AppShell`, ne rend rien hors saison.
- `AdventCalendar` est une fenêtre modale (comptée par `confirmationOpen`) : le village de nuit (`calendarScene.ts` : décor peint une fois, neige à 20 images par seconde), grand sapin (`AdventTree`) portant 24 boules en SVG pâte à modeler (`AdventBaubleArt`) en boutons, la 24 dorée au sommet et les autres dans un ordre mélangé fixe, placées en unités de conteneur (`cqh`) pour suivre la largeur du sapin. Ouvrir une boule envoie `season.openDoor` ; la boule s'efface quand l'état reçu la dit ouverte et laisse une fenêtre ronde sur le cosmétique gagné, dont l'aperçu (`startCosmeticPreview`) ne s'anime qu'au survol.
- Décor en saison : `TabGarland` tend une guirlande sur la barre d'onglets, une ampoule par agent à la couleur de son état, qui rejoint son pane au clic. `SnowLayer` (`snowLayer.ts`, ambiance activée et neige réglée) fait tomber la neige devant l'interface et l'accumule par colonnes de 3 px sur les éléments `data-snow` et la barre de statut, relus toutes les 400 ms : un élément déplacé ou redimensionné fait tomber sa neige, le pointeur la balaie. `seasonTimers.ts` lance les feux d'artifice à minuit le 1er janvier. Les réglages de saison sont dans `AmbianceSeasonFields`, sous l'intertitre « Noël ».
- `SleighFlyby` : traîneau en papier tiré par des compagnons (`blobSleigh.ts`, qui dessine un Père Noël et des rennes avec `drawFigure` et leurs cosmétiques) qui traverse le haut de la fenêtre dans un canvas sans pointeur, avec une zone cliquable qui le suit (`season.sleighClicked`, bulle « Ho ho ho ! ») ; son cadeau tombe sur la barre de statut et reste un bouton jusqu'à son ouverture (`season.giftOpened`).

### `src/agents/`

États des agents (section 11 de la spec). L'hôte lit les états écrits par les hooks Claude Code ; le web les reçoit dans `agent.states` et les présente.

- `longestWaitingFirst` (`agentSummary.ts`) classe les attentes de la plus ancienne à la plus récente : même ordre dans la palette, les cartes d'attention et le passage au pane en attente suivant.
- `attentionNotifier.ts` envoie `attention.raise` une seule fois par état-message, pour une attente nouvelle et non acquittée, et pour un passage à « Terminé », sauf un agent interrompu. Un pane qui apparaît dans `agentStore` (lancement, onglet reçu d’une autre fenêtre) n’apporte que son état de départ : seule une transition observée ensuite dans la fenêtre est signalée. L'hôte décide de la notification selon l'activation de la fenêtre et les réglages.
- Rejoindre un pane acquitte l'état de son agent. Aucune prise de focus ni changement de workspace automatique : la saisie n'est jamais interrompue.

### `src/claude/`

« Envoyer à Claude » (section 11 de la spec, « Envoyer à Claude »). `claudeContext.ts` (pur) : pastilles de contexte (sélection, sortie de commande, fichier, lignes de diff), extrait borné et débarrassé des caractères de contrôle et invisibles, texte composé (en-tête, extrait entre des clôtures plus longues que toute suite d'accents graves qu'il contient, puis message). `claudeRecipients.ts` : panes de Claude Code, ceux de l'onglet d'origine, puis du workspace, puis les autres. `claudeSendActions.ts` ouvre le dialogue (`claudeSendStore`, `ClaudeSendDialog`) et livre le texte.

- Le texte part par `terminal.paste`, en collage délimité puisque Claude Code l'active. Rien ne part vers un Claude en attente, dont la question ou l'autorisation prendrait les touches.
- Envoyer : Claude Code ignore une Entrée tant que le terminal ne lui a pas signalé le focus. `ESC [ I`, Entrée, puis `ESC [ O` quand le pane de Claude n'est pas celui qui reprend le focus, partent en trois écritures espacées de 80 ms : regroupées, Claude les lit comme du texte et les retire. Sans signalement du focus demandé par le programme, seule l'Entrée part.
- Insérer rejoint le pane de Claude (`joinPane`) ; Envoyer rend le focus au pane d'origine.
- `claudeLaunch.ts` (« Nouveau Claude à côté », destinataire `NEW_CLAUDE`) : split du pane d'origine, `claude` par `runAtStart`, puis remise du texte seulement quand l'agent du pane est `reported` (état écrit par les hooks, donc session ouverte et dossier approuvé), pas en attente, et que le terminal n'a rien écrit depuis 700 ms. Au-delà d'une minute ou si le pane disparaît, le texte va dans le presse-papiers. Le focus ne bouge pas à la remise, qui peut arriver bien après le geste.
- `claudeGitActions.ts` : lignes choisies du diff affiché (`diffSelection` de `gitStore`), préfixées comme un patch, avec le chemin absolu du fichier et la plage de numéros.

### `src/mcp/`

Outils du serveur MCP calculés côté interface (section 11 de la spec), un module par groupe d'outils. `mcpRequests.ts` reçoit `mcp.request` et répond toujours par `mcp.response`, avec `result` ou une `error` en français ; un outil inconnu demande de mettre Tily à jour.

- La requête désigne le pane appelant. Ce qu'un agent crée lui appartient (`owner`) ; `layoutOf` marque `caller`, `active`, `started` et `mine`, avec l'état d'agent et, pour un pane navigateur, adresse, titre, largeur et erreurs.
- Un pane pas encore affiché n'a pas de terminal : les outils des terminaux le refusent, comme un pane navigateur. Un onglet créé avec une commande s'affiche pour que son terminal démarre.
- Une action hors des panes de l'agent demande l'accord (`requireConsent` : file `mcpConsentStore`, `McpConsentDialog`, clignotement de la barre des tâches, refus d'office après 2 minutes) ; l'état du pane est revérifié après l'accord.
- `run` écrit par `terminal.input(…, false)`, qui passe par `onData` comme une frappe sans prendre le focus ; jamais dans le pane appelant, ni sur un shell terminé, un programme plein écran ou une commande en cours. `close` ne vise jamais le pane appelant ni son onglet, et se passe d'accord seulement pour un élément entièrement à l'agent et au repos.
- `waitFor` ne relit que les lignes nouvelles grâce à un repère xterm.js et laisse ConPTY finir de dessiner avant de conclure.
- Une suppression de worktree est refusée pour le dépôt principal, pour le worktree du pane appelant et tant qu'une autre confirmation de suppression est affichée ; sinon la confirmation de l'interface s'ouvre préremplie avec l'agent demandeur.
- Toute date rendue passe par `localIsoTime` (`mcpTime.ts`), y compris le `at` des journaux navigateur horodatés par l’hôte : ISO 8601 à l’heure locale avec décalage, à la milliseconde.
- Outils navigateur : sans pane indiqué, le dernier navigateur ouvert ou désigné par l'agent, sinon son dernier navigateur, sinon le seul de son onglet ou de Tily ; un navigateur jamais affiché est refusé. Les actions dans la page (`mcpBrowserInput.ts`) relaient l'élément visé et leurs options à l'hôte, qui les exécute.

- Outils de l'Atelier (`mcpAtelier.ts`) : réservés aux panes d'une mission (`missionContaining`), sans demande d'accord. Lancer un agent demande son dossier à l'hôte (`atelier.agent`), ajoute un pane nommé (`label`) appartenant au chef, recalcule la grille (`missionTree` : chef à gauche, agents en grille à droite), démarre le terminal même si la mission n'est pas affichée et remet la consigne par `deliverPrompt` (sans presse-papiers). Un terminal jamais ouvert dans le DOM reçoit le texte collé par `terminal.input` entre les marqueurs du collage entre crochets, car `terminal.paste` vide le `textarea` qu'il n'a pas encore. L'attente lit `useAgentStore` toutes les 500 ms ; un agent dont la consigne ou un message vient de partir compte au travail jusqu'à ce que ses hooks le disent, 20 s au plus.

### `src/activity/`

`activityView.ts` (spec WS-10) : regroupe les mesures par onglet d'après la session de la fenêtre (panes de l'onglet ; ceux d'une autre fenêtre sont ignorés, y compris dans le total), somme le processeur et la mémoire, formate les valeurs et classe par catégorie. `byCategory` détaille aussi chaque catégorie de plusieurs programmes par nom de processus (cinq au plus, par mémoire décroissante). `ActivityPanel` (bas de `WorkspaceTree`) s'abonne par `activity.subscribe` tant qu'il est déplié et que la page est visible (`usePageVisible` : fenêtre non réduite), et se désabonne sinon ; `activityStore` garde l'état déplié, les lignes ouvertes et la dernière mesure, sans persistance : l'encart est replié à chaque lancement.

### `src/statusLog/`

`statusLogActions.ts` (section 3 de la spec) : `startStatusLog` observe `hostStore.status` et envoie `statusLog.append` pour chaque nouveau message, sans toucher aux appelants de `setStatus` ; l'hôte horodate et renvoie l'entrée. Le journal garde 500 entrées, comme l'hôte.

### `src/update/`

`updateActions.ts` (section 13 de la spec) : aucune logique de version ni de téléchargement côté web. `installUpdate` envoie `update.install` ; une fois l'installeur prêt, il demande la fermeture de toute l'application à `closeGuard`, puis envoie `update.apply` ; `update.restart` déclenche `closeApplication`. `requestReleaseHistory` n'envoie `update.history` qu'une fois, à la première ouverture de la section « Notes de version » ; `ReleaseHistoryItem` affiche chaque version repliable, dans cette section comme dans la fenêtre de mise à jour (versions publiées depuis la version installée), seule la plus récente dépliée à l'ouverture (`useReleaseToggles`) ; `ReleaseNoteList` affiche les notes, et `ReleaseNote` rend le `code` et le **gras** des notes.

### `src/index.css`

Import Tailwind, police de symboles Nerd Font embarquée, tokens `--color-tily-*`.

- `--font-mono` est réservée au contenu de code : terminaux, diff, aperçu et édition de fichiers, sorties de commandes, texte collé, détail MCP, lignes de la recherche dans les terminaux, code des notes de version. Tout le reste est en `--font-sans`, en 11, 12, 13 ou 15 px, la racine étant à 13 px.
- Les couleurs saturées d'état d'agent (`--color-tily-status-*`) sont réservées aux icônes et pastilles d'agents. Le diff, les huit voies du graphe Git, les MR/PR fusionnées et la syntaxe ont leurs tokens.
- Contour `:focus-visible` global en `tily-focus` ; barres de défilement fines, sans flèches et discrètes partout, terminaux compris.
- Les valeurs de `@theme` sont celles de la couleur par défaut ; l'hôte remplace accents, fonds, bordures, textes et barres de défilement selon la couleur affichée (`appearance.theme`). Couleurs d'état, de diff, de voies Git et de syntaxe ne changent pas.

## Flux

1. `App` envoie `app.ready` ; l'hôte répond `app.hello` avec la session persistée (ou initiale), les shells disponibles, le texte des panes de la session précédente et les réglages de persistance. Le texte est injecté dans chaque pane avant le premier attachement ; un message `recovery` s'affiche en avertissement quand un fichier a été mis en quarantaine.
2. `sessionStore.load` charge la session ; `SplitView` rend l'arbre de l'onglet actif ; chaque `TerminalPane` demande `terminal.create` à son premier attachement.
3. Toute mutation du store produit une nouvelle session par partage structurel (Immer : objets non modifiés conservés, session produite figée, jamais de mutation en place) ; `App` la sauvegarde après 500 ms de calme via `session.save` et détruit les terminaux dont le pane n'existe plus (le texte est alors renvoyé pour purger `text.json`). Le texte des terminaux part indépendamment toutes les 30 s (seuls les panes modifiés ; l'historique déjà sérialisé est réutilisé, le reste l'est par tranches pendant les temps morts) et à la fermeture ; un échec d'écriture affiche « Non enregistré » dans le pied de page jusqu'à la prochaine écriture réussie.
4. `terminal.cwd` (émis à chaque prompt) met à jour `pane.path` et efface un échec ou une fin du shell signalés pour le pane ; quand ni le dossier ni le nom automatique de l'onglet ne changent, la session n'est pas modifiée : aucun rendu ni aucune sauvegarde ; le nom automatique de l'onglet, le contexte Git et les actions de dossier suivent ce chemin, ce qui couvre `wtr`. `terminal.pathMissing` (après `rmwt` ou au démarrage) marque le pane comme dossier disparu sans le fermer. `terminal.output` va directement à l'instance xterm.js sans passer par React.

## Règles

- Le modèle et le pont ne connaissent pas React. Les composants ne contiennent pas de logique métier : ils appellent les actions du store.
- Les handlers sont des fonctions nommées (`handleSelect`, `handleClose`), pas de lambdas inline avec logique dans le JSX.
- Enums TypeScript plutôt que types union pour les valeurs fermées (`SplitAxis`, `StatusLevel`, `Renderer`). `erasableSyntaxOnly` est désactivé pour cela.
- Couleurs via les tokens `tily-*` de `index.css`, jamais en dur dans les composants. Le thème xterm.js est centralisé dans `terminalRegistry` (`setTheme`), fourni par l'hôte avec la couleur de Tily ; la palette ANSI reste celle de xterm.js. Une couleur choisie par l'utilisateur (pastille, surlignage d'un nom) passe en style en ligne.
- Textes visibles en français. Les termes Git restent en anglais et invariables, employés comme des noms : Push, Pull, Fetch, Stash, Stage / Unstage (Staged / Unstaged), Merge, Rebase, Amend, Checkout, Cherry-pick (« Push vers origin/main », « Faites un pull »).
- Fichiers de moins de 400 lignes, un composant exporté par fichier.
- Interface sobre (section 3 de la spec) : une action secondaire est un bouton icône seul avec `aria-label` et infobulle « action (raccourci) », sans geste secondaire (double-clic, glisser, clic droit), sauf le Ctrl + clic sur la branche de l'en-tête d'un pane, qui ouvre la vue Git et que son infobulle rappelle ; les actions principales et les états importants gardent leur texte ; aucune aide clavier permanente dans un dialogue, le raccourci va dans l'infobulle de son bouton (« Entrée », « Échap ») ; une explication détaillée va dans un `InfoTip`.

## Commandes

```
cd web
pnpm install
pnpm dev        # serveur Vite sur http://localhost:5173, à combiner avec TILY_WEB_DEV_URL côté hôte
pnpm build      # tsc -b puis vite build vers web/dist
pnpm lint       # oxlint
```

L'interface web n'a pas de tests automatisés ; le modèle est validé côté hôte par `SessionValidator` et ses tests xUnit.
