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

Le dernier argument filtre par préfixe d'identifiant ou de section : `T`, `W`, `F`, `K`, `X`, `G`, `R`, `P`, `B`, `A`, `M`, `C`, `U`, `Z`. Les phases `FRESH`, `PRE`, `RESTORE`, `CORRUPT1` et `CORRUPT2` ne tournent que si elles sont nommées.

## Ce que la batterie touche hors de l'instance

- Le presse-papiers de Windows.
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
