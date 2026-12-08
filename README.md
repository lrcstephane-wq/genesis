# Idéo Genesis

C# / WinForms / .NET Framework 4.8. Pilotage COM externe de TopSolid Wood V6.22.

Télécharger Genesis.zip depuis Releases, extraire dans un dossier utilisateur accessible en écriture, lancer Genesis.exe. Ouvrir TopSolid avant de connecter. Le ProgID est configurable; le démarrage COM est optionnel. La connexion réelle et le choix x86 sont à valider sur V6.22. Les commandes sont en lecture seule. Incrémenter Version dans Genesis.csproj pour chaque release.


V0.2 : exploration des paramètres numériques, valeurs et unités, modification des paramètres basiques de longueur ou sans dimension après confirmation, recalcul manuel. Tester sur une copie de fichier TOP. Aucune sauvegarde automatique.

V0.2.1 : mise à jour autonome sans PowerShell, journal des étapes et messages d'erreur. Installation manuelle de cette version si l'ancien updater échoue.

V0.2.2 : accès explicite à IDocumentDesign via QueryInterface et IDispatch, IID découvert dans la bibliothèque COM locale. À valider en situation réelle.

V0.2.3 : résolution de Parameters directement sur IDispatch de IDocumentDesign plutôt que sur ITypeInfo ; diagnostic HRESULT explicite.

V0.2.4 : lecture indépendante via IParameter/IElement et inventaire des composants insérés (code, variante, document source). Modification des paramètres temporairement désactivée pour validation. Le pilotage des paramètres par occurrence n'est pas encore implémenté.

V0.2.5 : diagnostic d'un seul paramètre dans un processus STA indépendant, journal progressif et arrêt du processus de diagnostic après 30 s. La lecture exhaustive est désactivée. Le diagnostic utilise uniquement une instance COM déjà enregistrée dans la ROT.

V0.2.6 : le diagnostic isolé respecte l'autorisation d'activation COM choisie dans Genesis et vérifie le document actif avant toute lecture. L'activation peut ouvrir une nouvelle instance si le serveur COM le décide ; aucun document n'est modifié ni fermé.

V0.2.7 : fenêtre de lecture progressive, 20 paramètres par défaut (limite réglable), processus isolé, arrêt manuel et délai d'inactivité de 30 secondes. Mise en cache des IID et DISPID dans chaque processus. Valeurs API brutes, aucune écriture.

V0.2.8 : désignation des paramètres, conversion des longueurs en mm, lecture jusqu'à 10000 lignes par défaut. Diagnostic isolé expérimental GetConstituents sur les composants, sans présumer que les pilotes y figurent. Aucune écriture.

V0.2.9 : modification nominale expérimentale via IParameter.NominalValue PROPERTYPUT, limitée aux paramètres numériques modifiables identifiés par @, hors séparateurs. Vérification du document, index, identité, valeur précédente et unités programme. Processus isolé, confirmation et relecture. Aucun enregistrement ni recalcul automatique. Tester sur une copie.

V0.2.10 : accès direct à ProgramUnitLength via le dispatch par défaut du document, repli sur interface explicite puis unité inconnue. La lecture reste possible si cette propriété échoue ; aucune écriture de longueur sans unité vérifiée.

V0.3.0 : sélection interactive via IApplication.Asks / IAsks.AskElement et AskParameter (arguments OUT). Diagnostic dans processus STA séparé, annuler dans TopSolid avant de fermer. Aucun changement de modèle. Le marshaling OUT dynamique reste à tester sur V6.22.

V0.4.1 : diagnostic des points, coordonnées API, niveau, couche, Blanked et Visible ; démasquage ciblé ; nom facultatif et Synchronize après création. Visible est en lecture seule. Les couches et niveaux ne sont pas modifiés.
