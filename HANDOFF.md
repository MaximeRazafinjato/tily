# Document de Passation

## Objectif

Concevoir la version 3.0 de Tily, « L’atelier d’agents » : faire de Tily l’endroit où l’on confie une tâche à Claude Code, où on lui montre ce qu’on voit, où on relit son travail et où on le livre, sans copier-coller.

Phase en cours : conception fonctionnelle (écrans et parcours). Aucune conception technique ni aucun code n’ont encore été produits.

## Progression actuelle

**Cadrage avec l’utilisateur (1ᵉʳ décembre 2026)**

- Public de la 3.0 : son équipe. Des collègues installent Tily sans son profil PowerShell ni sa stack.
- Irritants prioritaires :
  - relire le travail des agents ;
  - montrer des choses à Claude sans copier-coller.
- Exclusions de la spec rouvertes : orchestration d’agents, recherche dans le contenu des fichiers.
- Exclusions maintenues : processus qui survivent à la fermeture de Tily, thèmes (l’ambiance suffit).
- Cap retenu, « L’atelier d’agents » :
  - Confier : une tâche devient un worktree avec son Claude, jusqu’à la MR.
  - Montrer et Relire.
  - Chercher, en appui.
  - Un socle Équipe.
- L’utilisateur a laissé carte blanche sur le contenu.

**Livrable : `.claude/plans/tily-3.0-atelier-plan-fonctionnel.html`**

C’est un fichier HTML autonome, à ouvrir dans un navigateur ou dans l’aperçu de Tily. Il contient :

- les décisions prises ;
- six concepts (Tâche, Atelier, Lot, Tour, Revue/remarque, Montrer) et le cycle de vie d’une tâche ;
- le parcours phare « de l’issue à la fusion » et quatre autres parcours ;
- 15 écrans maquettés aux couleurs réelles de Tily :
  - É1 Atelier
  - É2 Nouvelle tâche
  - É3 Workspace de tâche et vue « Tâche »
  - É3b Livrer (MR, CI, nettoyage)
  - É4 Lot en vagues
  - É5 Envoyer à Claude
  - É6 Blocs de commandes et erreurs du navigateur
  - É7 Pointer un élément de la page
  - É8 Capture annotée
  - É9 Revue de branche
  - É10 Depuis ma dernière revue
  - É11 Tours de l’agent
  - É12 MR d’un collègue
  - É13 Recherche et historique d’une ligne
  - É14 Premier lancement
  - É15 Configuration d’équipe
- les raccourcis proposés (touches vérifiées libres) ;
- un découpage en 5 bêtas ;
- les inspirations, les pièges évités et ce qui a été écarté ;
- 6 questions ouvertes, avec cases à cocher et un bouton « Copier les réponses ». **L’utilisateur n’y a pas encore répondu.**

Un premier document de pistes (`.claude/plans/tily-3.0-pistes.html`) est resté local, hors Git ; son contenu utile est résumé ici.

**Décisions prises, et pourquoi**

- **Une tâche = un workspace sur son worktree.** Le panneau des workspaces reste la navigation ; une « vue Agents » séparée dans le panneau de gauche (issue #118) a été abandonnée par l’utilisateur. L’Atelier est une vue d’ensemble à la demande, comme le graphe Git. Le détail vit dans une nouvelle vue « Tâche » du panneau de droite.
- **Un lot = un groupe de workspaces.** Il réutilise la couleur, la note et le repli.
- **Les statuts suivent les faits** (agent, revue, forge) et ne se déplacent jamais à la main : cela évite les statuts qui oscillent, reprochés aux kanbans d’agents.
- **Trois agents en parallèle par défaut** : au-delà, la revue devient le goulot (retours d’utilisateurs d’outils similaires).
- **Une tâche qui en attend une autre démarre sur proposition**, avec une option par lot « démarrer la suite sans me demander ». C’est cohérent avec la règle de la spec : jamais d’ouverture automatique.
- **Sources de tâches** : texte libre, issues GitLab et GitHub (par `glab` et `gh`, déjà utilisés), modèles d’équipe. Jira plus tard. Pour les MR des collègues : GitLab d’abord.
- **Rien de destructif sans confirmation.** « Annuler un tour » garde la conversation de Claude et peut se rétablir.
- **Écartés** : variantes (plusieurs Claude sur la même tâche), notifications mobiles.
- **À ne pas rouvrir** (`CLAUDE.md`) : Leader Ctrl+Espace, palette Ctrl+P, shell par défaut Windows PowerShell 5.1, agent suivi = Claude Code, Ctrl+Maj+F = recherche dans les terminaux.

## Ce qui a fonctionné

- **Lire toute la spec (`docs/specifications-terminal.md`) avant de proposer.** Les idées s’appuient sur l’existant : worktrees natifs, hooks Claude déjà installés (`UserPromptSubmit`, `Stop`, `PermissionRequest`…), serveur MCP, navigateur intégré, vue Git, MR/PR.
- **Poser quelques questions de cadrage courtes avant de rédiger.**
- **Recherche Mobbin** (écrans de Devin, Graphite, Cursor, Linear, Lovable, Base44, Magnific, Figma), complétée par une recherche web sur les outils d’agents (Conductor, Codex, Antigravity, Orca, Warp, GitHub Copilot…). Les liens sont dans la section « Inspirations » du plan.
- **Maquettes en HTML/CSS** avec les vrais jetons de couleur de `web/src/index.css` (`--color-tily-*`).
- **Vérification du rendu par captures d’Edge sans fenêtre** (`msedge --headless=new --screenshot`), sur une copie temporaire qui n’affiche que la section visée (CSS `:target`). Cela évite d’ouvrir quoi que ce soit dans le Tily de l’utilisateur.

## Ce qui n’a pas fonctionné

- **Capturer une section par son ancre (`fichier.html#section`)** : la page ne défile pas avant la capture, qui montre le haut de page ou une page vide. Il faut masquer les autres sections plutôt que faire défiler.
- **Pièges CSS dans les maquettes, déjà corrigés dans le fichier** :
  - une classe générique partagée entre deux usages ;
  - des sélecteurs descendants qui déformaient les pastilles numérotées ;
  - des légendes en grille cassées par des liens.
- **Cadres d’invite de Claude dessinés en caractères de boîte** : ils se désalignent dès que les lignes n’ont pas la même longueur. Utiliser un cadre CSS.

## Prochaines étapes

1. **Recueillir les réponses.** Ouvrir le plan et faire répondre l’utilisateur aux 6 questions de la section « Questions » (bouton « Copier les réponses ») :
   - nom de la vue d’ensemble ;
   - « Plan d’abord » coché par défaut ;
   - « Annuler un tour » ;
   - lots = groupes de workspaces ;
   - bêta de départ ;
   - écrans à couper.

   Intégrer ses réponses dans le plan.
2. **Figer le périmètre de la 3.0.0-beta.1.** Proposé : Montrer et Chercher, plus l’intégration Claude tenue à jour après chaque mise à jour de Tily.
3. **Créer les issues GitHub de chaque bêta** dans `MaximeRazafinjato/tily` (le backlog vit uniquement là), en français, avec le besoin utilisateur et les critères d’acceptation.
4. **Mettre à jour la spec `docs/specifications-terminal.md` à chaque livraison.** Elle décrit l’application telle qu’elle est, au présent, sans statut ni historique.
5. **Seulement ensuite, la conception technique.** Lire `docs/BACKEND_ARCHITECTURE.md`, `docs/FRONTEND_ARCHITECTURE.md` et `docs/TESTING.md` avant tout code.
6. **Vérifier tôt la faisabilité de ces points :**
   - écrire dans l’invite de Claude Code pendant qu’il travaille ;
   - laisser Claude lire et marquer les remarques, et joindre ses preuves, par le serveur MCP ;
   - prendre un instantané du dossier à chaque prompt, pour « Tours » et « Annuler un tour » ;
   - sélectionner un élément dans un pane navigateur ;
   - lire et publier les fils de discussion GitLab par `glab api`.

**Fichiers** : `.claude/plans/tily-3.0-atelier-plan-fonctionnel.html` (le plan) et ce `HANDOFF.md`, sur la branche `docs/plan-3.0-atelier`, partie de `develop`.
