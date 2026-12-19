# 1. Remove orphaned metadata for deleted files
Remove-Item `
  Assets/Maps/western_front_1916.jpg.import, `
  Assets/Shaders/parchment_map.gdshader.uid, `
  Scripts/Campaign/CampaignMapTexture.cs.uid, `
  Scripts/Campaign/FrontlineStrings.cs.uid, `
  Scripts/Campaign/ReliefMapBuilder.cs.uid, `
  Scripts/Campaign/SectorGraph.cs.uid, `
  Scripts/Campaign/WarTableBuilder.cs.uid

# 2. Verify build + existing tests pass before locking baseline
dotnet test

# 3. Commit baseline and isolate the visual overhaul on its own branch
git add -A
git commit -m "Baseline: pre-AAA visual overhaul"
git checkout -b visual-overhaul