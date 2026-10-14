# Toy Troubles

CS 4361 team project (Theme 2, an interactive game). You play a toy left in the washer/dryer room that must find its way to the child's bedroom before the family returns while avoiding the floor.

Repo: https://github.com/SXT230118/toy-troubles

## Unity version

Everyone must use exactly this editor version:

    m_EditorVersion: 6000.6.5f1

Template: 3D (URP)!! Opening the project in a different version can trigger an upgrade and change project files for everyone.

## One-time setup

1. Install Git for Windows (includes Git Bash): https://git-scm.com
2. Install Unity Hub and sign in with a Unity ID.
3. In the Hub, go to Installs > Install Editor and install the version above (use the Archive link if it is not listed).
4. Accept the GitHub collaborator invite for this repo.
5. Clone into a normal, non-OneDrive folder (loose directions below)

        mkdir -p /c/dev
        cd /c/dev
        git clone https://github.com/SXT230118/toy-troubles.git

6. In Unity Hub: Add > Add project from disk, and select the cloned toy-troubles folder.
7. Try opening the project sooner rather than later. The first open takes a few minutes while Unity rebuilds the Library folder.
8. Open Assets/Scenes/House.unity.

## Daily workflow

Before starting, make sure to:

    git pull

Save in Unity (Ctrl+S), then:

    git add .
    git commit -m "Short description of what you did"
    git push

Run `git status` after committing. If more files show as modified (Unity sometimes writes settings late), add and commit them too.

## House layout and scale

The house shell (floors, walls, doorways, decorative closed doors) lives in Assets/Scenes/House.unity under the House object. It is built at 2x scale from the initial drawing. Further modifications should be discussed as a group: one grid square on the floorplan is 2 m. Units are meters. The origin is the bottom-left corner of the hallway, x goes right, z goes up the floorplan.

Room corners (x, z) for prefab origins:

| Room | Corner (x, z) | Width x Depth |
|---|---|---|
| Hallway | (0, 0) | 16 x 4 |
| Living room | (0, 4) | 10 x 8 |
| Kitchen | (0, 12) | 6 x 4 |
| Mudroom / laundry | (6, 12) | 4 x 4 |
| Child's bedroom | (16, 0) | 6 x 6 |

The patio, middle bedroom, closet, and bathroom are not modeled. They are represented only by closed decorative doors.

## Team rules

- Do not edit House.unity or the shell walls, floors, or doors. Only one person edits a scene or prefab at a time, because Unity scene files merge badly.
- Build your room as a prefab in Assets/Rooms/<RoomName>/ with its origin at the room corner from the table above.
- Room prefabs contain contents only: furniture, props, lights, and anything the player can climb on. The shell owns walls, floors, and doorways.
- Keep .blend files outside Assets/ (for example in BlenderSources/ at the repo root). Export FBX files into Assets/.
- In Blender use metric units at scale 1.0, then check the imported size in Unity against a 1 m cube.
- GitHub rejects files over 100 MB, so keep textures and audio small.
- Pull often, commit often.
