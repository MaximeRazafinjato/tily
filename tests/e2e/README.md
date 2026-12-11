# Batterie de tests de bout en bout

Rejoue des scénarios sur une version publiée de Tily, dans une instance isolée par `TILY_DATA_DIR`. Le harnais pilote l'interface par le protocole DevTools de WebView2 et lit les panes par le pipe MCP de l'instance. Il sert à valider une modification de la publication (trim, mise à jour du Windows App SDK…) en comparant deux builds.

## Prérequis

- Node.js 22 ou plus récent (WebSocket natif), Git Bash, Python (serveur web de test).
- `gh` connecté à GitHub pour R-01 et R-02 (lecture seule), `glab` pour R-03.
- `sqlcmd` et une instance SQL Server locale en authentification Windows pour P-06 : une base `TilyE2eSource…` est créée puis supprimée.
- Les builds à comparer, publiés dans `%TILY_E2E_DIR%\<build>` (par défaut `%TEMP%\tily-e2e`), avec `tily-mcp.exe` en natif à côté de `Tily.exe` :

```powershell
$work = "$env:TEMP\tily-e2e"
dotnet publish src\Tily.Host\Tily.Host.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained -o "$work\A"
dotnet publish src\Tily.Mcp\Tily.Mcp.csproj -c Release -r win-x64 -o "$work\mcp-aot"
Copy-Item "$work\mcp-aot\tily-mcp.exe" "$work\A\tily-mcp.exe" -Force
```

Entre deux publications qui ne diffèrent que par un réglage du trim, supprimer `src\Tily.Host\obj\x64\Release\<tfm>\win-x64\linked` : sinon `dotnet publish` réutilise les assemblies déjà rognées.

## Lancement

```powershell
node tests\e2e\run.mjs A 9411
node tests\e2e\run.mjs B 9412 "$env:TEMP\tily-e2e\data-A-pre" "$env:TEMP\tily-e2e\results-A\snapshot.json"
```

`run.mjs` enchaîne :

1. les fixtures ;
2. trois premiers lancements sur un dossier vide ;
3. la batterie complète ;
4. la fermeture avec confirmation ;
5. la relance et la restauration de la session ;
6. deux lancements sur une session corrompue ;
7. le contrôle du journal d'événements Windows.

Avec les deux derniers arguments, le build relit aussi les données écrites par un autre build, comme lors d’une mise à jour : `data-<build>-pre` est la copie des données de ce build juste après la fermeture qui suit la batterie, avant toute relance. Les résultats sont dans `%TILY_E2E_DIR%\results-<build>\all.json` : `OK`, `KO` avec le détail, `NR` pour un test non lancé (manuel ou écarté) et sa raison.

Une section seule se rejoue sur une instance déjà lancée :

```powershell
$env:FXDIR = "fx-A"
node tests\e2e\start.mjs A 9411 "$env:TEMP\tily-e2e\data-A"
node tests\e2e\battery.mjs A 9411 "$env:TEMP\tily-e2e\data-A" G,B-0
```

Le dernier argument filtre par préfixe d'identifiant ou de section : `T`, `W`, `F`, `K`, `X`, `G`, `R`, `P`, `B`, `A`, `M`, `C`, `U`, `Z`. Les phases `FRESH`, `PRE`, `RESTORE`, `CORRUPT1` et `CORRUPT2`, et la section `Y`, ne tournent que si elles sont nommées.

## Section Y : synchronisation entre deux instances

La section `Y` lance elle-même deux instances du build **Debug** (le faux Drive n’existe pas en Release), `A` et `B`, qui partagent un faux Drive. Elle ne tourne que si elle est nommée seule :

```powershell
dotnet build Tily.slnx
node tests\e2e\battery.mjs sync 9351 - Y
```

- Exécutable : `src\Tily.Host\bin\Debug\<tfm>\win-x64\Tily.exe` du dépôt, ou `TILY_E2E_EXE`. `tily-mcp.exe` est pris à côté.
- Ports DevTools : le premier libre à partir du port donné pour `A`, le suivant libre pour `B`.
- Dossiers, sous le chemin long de `%TEMP%` (le faux Drive refuse un chemin court 8.3 du type `NOMUTI~1`) : `tily-sync-a`, `tily-sync-b`, `tily-fake-drive` (`TILY_SYNC_FAKE_DRIVE_DIR` des deux instances) et `tily-sync-projects` (racine des projets des deux PC). Ils sont recréés au début et supprimés à la fin (`Y-NET`).
- Résultats et captures dans `%TILY_E2E_DIR%\results-sync\`.
- Avant d’ouvrir ou d’attendre un pane navigateur (Y-10 sur B, Y-11 sur A), la fenêtre de l’instance est restaurée et remise au premier plan sans être activée : une fenêtre réduite ne rend plus son interface, et un pane navigateur ne démarre qu’une fois rendu.

| Test | Scénario |
| --- | --- |
| Y-01 | A active la synchronisation : avertissement, clé de secours affichée une fois, « Copier » passe par l’hôte et jamais par `navigator.clipboard`, clé absente de tout fichier du dossier de données. |
| Y-02 | A renomme un workspace et envoie : noms opaques, tailles en paliers, aucun nom de workspace ni de PC en clair sur le faux Drive. |
| Y-03 | B saisit le code de A ; A voit le nom et l’empreinte de B et l’ajoute ; B applique l’aperçu sans valider ; `shells.json`, `editor.json` et `updates.json` de B, relevés avant cette première application, restent inchangés. `Y-03-nom` vérifie que le nom saisi sur B avant l’appairage est celui annoncé à A. |
| Y-04 | `tily_layout`, par `tily-mcp.exe` dans un pane de B, montre « Workspace N » ; renommé à la main, le vrai nom apparaît et la quarantaine est levée. |
| Y-05 | Texte des panes : sortie avec OSC 52, OSC 6973 et `ESC[8m` sur A ; sur B, aucun accès au presse-papiers, aucune commande, texte masqué visible à l’écran (rendu DOM forcé par perte du contexte WebGL du pane, historique remonté à la molette), `read_pane` vide jusqu’à « Valider le texte ». |
| Y-06 | Un octet du bloc de session modifié sur le faux Drive : B refuse en bloc avec l’avertissement « Signature invalide », `session.json` inchangé. |
| Y-07 | Préférences reçues : `shells.json`, `editor.json` et `updates.json` de B identiques octet pour octet à leur état d’avant la première application (Y-03). |
| Y-09 | Démarrage de secours : `sync\applying.json` en phase `applied`, B relancé ; aucun shell enfant de `Tily.exe` (`Get-CimInstance Win32_Process`) ni invite avant « Garder la configuration reçue », un shell après. |
| Y-14 | B crée un workspace propre à B et un homonyme d’un workspace que A crée et envoie, avec un programme en cours dans chacun ; l’aperçu propose « Ajouter les workspaces reçus » par défaut (un programme arrêté), puis « Remplacer mes workspaces » (deux) ; l’ajout garde le workspace et le pane de B, hors quarantaine, et remplace l’homonyme. |
| Y-15 | A ferme tous ses workspaces après son envoi ; « Récupérer » ouvre « Remettre la configuration du Drive ? », sans choix, qui les remet ; « Récupérer » suivant : « Ce PC est déjà à jour avec le Drive. ». |
| Y-10 | Pane navigateur reçu avec Adresses : « Ouvrir example.com » dans l’en-tête, rien chargé avant le clic, `tily_browser_snapshot` refusé. |
| Y-12 | Fenêtre détachée de B : `sync.send` refusé ; renommer l’onglet reçu détaché lève sa quarantaine. |
| Y-08 | A retire B : nouvelle clé de secours sur A, B en phase `removed`, aucun fichier d’avant le retrait ni ancien registre sur le faux Drive. |
| Y-11 | Téléchargements dans un pane navigateur de A : `.exe` bloqué sans confirmation, `.zip` soumis à confirmation puis annulé. |
| Y-13 | Signature du registre falsifiée sur le faux Drive, A relancé : la vérification discrète du démarrage le signale. |

Les instances sont toujours fermées par `window.close`. Un `taskkill /F` laisse des processus `msedgewebview2` orphelins que Windows refuse ensuite d’arrêter : ils gardent le port DevTools et verrouillent le dossier `WebView2` jusqu’au redémarrage du poste.

## Ce que la batterie touche hors de l'instance

- Le presse-papiers de Windows (Y-01 y copie une clé de secours de test).
- `~/.claude.json` (serveur MCP `tily`) et `~/.claude/settings.json` (hooks) : `run.mjs` les sauvegarde au début, et M-03 et A-05 les restaurent à la fin de leur test.
- Une base temporaire sur le SQL Server local (P-06).
- Le dépôt Tily lui-même, en lecture, pour lister ses PR (R-01).

## Fichiers

| Fichier | Rôle |
| --- | --- |
| `run.mjs` | Orchestration d'un passage complet pour un build. |
| `battery.mjs` | Scénarios, regroupés par section. |
| `helpers.mjs` | Lancement d'une instance, session de pilotage (palette, Leader, lecture et écriture des panes). |
| `lib.mjs` | Client DevTools, appel du pipe MCP de l'instance, enregistrement des résultats. |
| `mcpcli.mjs` | Client stdio de `tily-mcp.exe`, comme Claude Code. |
| `fixtures.sh` | Dépôt Git de test avec son distant, fichiers d'encodages, page web de test. |
| `prepare.mjs`, `start.mjs`, `probe.mjs` | Préparer un dossier de données, lancer une instance, évaluer une expression ou appeler un outil MCP. |
| `editor.cmd` | Éditeur factice : il note les fichiers qu'on lui demande d'ouvrir. |
| `sync.mjs` | Section Y : préparation et lancement des deux instances, scénarios Y-01 à Y-04, nettoyage. |
| `syncContent.mjs`, `syncSafety.mjs` | Section Y : texte, falsification, préférences, secours ; adresses, fenêtre détachée, retrait, téléchargements, registre falsifié. |
| `syncDriver.mjs` | Section Y : pilotage d’une instance (enregistrement des messages `sync.*`, Paramètres > Synchronisation, dialogues, faux Drive). |
