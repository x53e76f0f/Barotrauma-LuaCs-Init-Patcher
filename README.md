# TempPatcher (Barotrauma LuaCs Menu Auto-Init)

## English

### What this patch does
This tool patches `Barotrauma.dll` so LuaCs mods are initialized reliably when returning to the main menu.

It applies these changes:
1. Ensures LuaCs init guard after `MainMenuScreen.Select()` in `GameMain.Load()`.
2. Ensures LuaCs init guard before `ret` in `MainMenuScreen.Select()`.
3. Removes `LuaCs.Stop()` in:
   - `GameMain.QuitToMainMenu(bool save)`
   - `GameClient.Quit()`

This helps client-side LuaCs mods come back automatically after leaving a round/server.

### Important
1. Close Barotrauma before patching (otherwise `Barotrauma.dll` is locked).
2. The tool creates a backup:
   - `Barotrauma.dll.bak_luacs_autopatch`
3. Game updates may overwrite patched DLL. Run patcher again after updates.
4. Patching game binaries can affect compatibility with some servers/mod setups.

### Build (for developers)
From repository root:

```powershell
dotnet publish .\TempPatcher\TempPatcher.csproj -c Release -r win-x64 -p:PublishSingleFile=true --self-contained true
```

Resulting EXE:

`TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe`

### Run (for users)

#### 1) Check status
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" status
```

#### 2) Apply patch
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" apply
```

#### 3) Restore original DLL
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" restore
```

### Optional: custom game directory
Default game dir:
`C:\Program Files (x86)\Steam\steamapps\common\Barotrauma`

You can pass another game path as 2nd argument:

```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" apply "D:\SteamLibrary\steamapps\common\Barotrauma"
```

### Steam Workshop embed pattern (for your mods)
Use these snippets in your Workshop description so users can find this patcher.

#### Steam BBCode (recommended)
```text
[h2]Main Menu Compatibility[/h2]
[quote]
This mod uses LuaCs in Main Menu context.
If your LuaCs environment does not auto-reload when returning to menu, use the patcher:
[url=https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher]LuaCs Menu Auto-Init Patcher[/url]
[/quote]
```

#### Steam BBCode button-style link
```text
[url=https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher][b]Download LuaCs Menu Auto-Init Patcher[/b][/url]
```

#### GitHub Markdown badge (for README in your mod repos)
```md
[![LuaCs Menu Auto-Init](https://img.shields.io/badge/Barotrauma-LuaCs%20Menu%20Auto--Init-blue)](https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher)
```

---

## Русский

### Что делает патч
Утилита патчит `Barotrauma.dll`, чтобы LuaCs моды стабильно поднимались при возврате в главное меню.

Изменения:
1. Добавляет guard инициализации LuaCs после `MainMenuScreen.Select()` в `GameMain.Load()`.
2. Добавляет guard инициализации LuaCs перед `ret` в `MainMenuScreen.Select()`.
3. Убирает `LuaCs.Stop()` в:
   - `GameMain.QuitToMainMenu(bool save)`
   - `GameClient.Quit()`

Это нужно, чтобы клиентские LuaCs моды автоматически подтягивались после выхода из раунда/сервера.

### Важно
1. Перед патчем закройте Barotrauma (иначе `Barotrauma.dll` занят процессом).
2. Патчер создаёт бэкап:
   - `Barotrauma.dll.bak_luacs_autopatch`
3. После обновления игры DLL может быть перезаписан — просто запустите патчер снова.
4. Патч бинарника игры может влиять на совместимость с отдельными серверами/сборками.

### Сборка (для разработчика)
Из корня репозитория:

```powershell
dotnet publish .\TempPatcher\TempPatcher.csproj -c Release -r win-x64 -p:PublishSingleFile=true --self-contained true
```

Готовый EXE:

`TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe`

### Запуск (для пользователя)

#### 1) Проверить статус
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" status
```

#### 2) Применить патч
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" apply
```

#### 3) Откатить изменения
```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" restore
```

### Необычный путь к игре (опционально)
По умолчанию:
`C:\Program Files (x86)\Steam\steamapps\common\Barotrauma`

Если игра в другом месте, передайте путь вторым аргументом:

```powershell
& ".\TempPatcher\bin\Release\net8.0\win-x64\publish\TempPatcher.exe" apply "D:\SteamLibrary\steamapps\common\Barotrauma"
```

### Паттерн embed для Steam Workshop (для ваших модов)
Используйте эти шаблоны в описании Workshop-мода, чтобы ссылаться на патчер.

#### Steam BBCode (рекомендуется)
```text
[h2]Совместимость с главным меню[/h2]
[quote]
Этот мод использует LuaCs в контексте главного меню.
Если LuaCs не перезапускается автоматически при возврате в меню, используйте патчер:
[url=https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher]LuaCs Menu Auto-Init Patcher[/url]
[/quote]
```

#### Steam BBCode ссылка-кнопка
```text
[url=https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher][b]Скачать LuaCs Menu Auto-Init Patcher[/b][/url]
```

#### GitHub Markdown badge (для README ваших репозиториев)
```md
[![LuaCs Menu Auto-Init](https://img.shields.io/badge/Barotrauma-LuaCs%20Menu%20Auto--Init-blue)](https://github.com/x53e76f0f/Barotrauma-LuaCs-Init-Patcher/tree/main/TempPatcher)
```
