extends SceneTree

# Run with a separate Godot user directory so this check never sees a player's save.
var folder = OS.get_environment("TINYSWEET_UI_TEST")
var failure = false

func _initialize():
    if folder.is_empty() or not ProjectSettings.globalize_path("user://").begins_with(folder + "/") or \
            FileAccess.file_exists("user://saves/world-v1.json") or FileAccess.file_exists("user://saves/world-v1.json.bak"):
        printerr("Use a disposable, isolated APPDATA path for the UI test")
        quit(1)
        return
    run.call_deferred()

func check_mode(expected, label):
    print(label, " mouse=", Input.mouse_mode)
    if expected != Input.mouse_mode:
        failure = true

func capture(filename):
    await RenderingServer.frame_post_draw
    var image = root.get_texture().get_image()
    var result = image.save_png(folder + "/" + filename + ".png")
    if result != OK:
        failure = true

func press(code):
    var key = InputEventKey.new()
    key.keycode = code
    key.pressed = true
    Input.parse_input_event(key)
    await process_frame
    key = key.duplicate()
    key.pressed = false
    Input.parse_input_event(key)
    await process_frame

func hold(code, down):
    var key = InputEventKey.new()
    key.keycode = code
    key.physical_keycode = code
    key.pressed = down
    Input.parse_input_event(key)
    await process_frame

func click(x, y):
    var event = InputEventMouseButton.new()
    event.position = Vector2(x,y) * Vector2(root.size) / Vector2(1600,900)
    event.button_index = MOUSE_BUTTON_LEFT
    event.pressed = true
    Input.parse_input_event(event)
    await process_frame
    event = event.duplicate()
    event.pressed = false
    Input.parse_input_event(event)
    await process_frame

func mouse(button, down):
    var event=InputEventMouseButton.new()
    event.pressed=down
    event.button_index=button
    Input.parse_input_event(event)
    await process_frame

func run():
    root.add_child(load("res://Main.tscn").instantiate())
    for i in 24:
        await process_frame
    check_mode(Input.MOUSE_MODE_VISIBLE,"title")
    await capture("title")
    await click(268, 484)
    await press(KEY_LEFT)
    if not FileAccess.file_exists("user://camera.cfg"):
        failure = true
    await press(KEY_RIGHT)
    await capture("options")
    await click(271, 557)
    await capture("bindings")
    await click(433,401)
    await press(KEY_J)
    await capture("changed")
    await press(KEY_ESCAPE)
    await press(KEY_ESCAPE)
    await click(268, 408)
    check_mode(Input.MOUSE_MODE_CAPTURED,"game")
    await capture("play")
    await press(KEY_TAB)
    check_mode(Input.MOUSE_MODE_CONFINED,"panel")
    await capture("gear")
    await click(551,260)
    await click(1150,652)
    await capture("tools")
    await click(482,232)
    await press(KEY_R)
    await click(1191,363)
    await press(KEY_F5)
    var starting_state=FileAccess.get_file_as_string("user://saves/world-v1.json")
    var packtest=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not packtest.Places["1009"].Turned or packtest.Places["1009"].Parent!=1004:
        printerr("Wrench did not move to belt")
        failure=true
    await click(395,64)
    await capture("clinic")
    await click(535,64)
    await capture("storage")
    await press(KEY_ESCAPE)
    check_mode(Input.MOUSE_MODE_CAPTURED,"game again")
    await press(KEY_ESCAPE)
    check_mode(Input.MOUSE_MODE_VISIBLE,"pause")
    await capture("pause")
    await click(253, 487)
    await click(238, 644)
    await click(229, 485)
    await capture("continue")
    await click(242, 404)
    check_mode(Input.MOUSE_MODE_CAPTURED,"continue")
    await press(KEY_J)
    await create_timer(0.28).timeout
    await capture("jump")
    await create_timer(0.55).timeout
    await hold(KEY_CTRL, true)
    await create_timer(0.25).timeout
    await capture("crouch")
    await hold(KEY_CTRL, false)
    await press(KEY_V)
    await hold(KEY_W,true)
    await create_timer(3.3).timeout
    await hold(KEY_W,false)
    await capture("gate")
    await press(KEY_E)
    await create_timer(0.3).timeout
    await capture("factory")
    await press(KEY_F5)
    var save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    var initial=save.Items.size()
    if not save.Raid.Active:
        printerr("Expected to reach the factory by walking to the vault")
        failure=true
    await mouse(MOUSE_BUTTON_RIGHT,true)
    await create_timer(0.28).timeout
    await capture("aim")
    await mouse(MOUSE_BUTTON_LEFT,true)
    await mouse(MOUSE_BUTTON_LEFT,false)
    await process_frame
    await capture("tracer")
    await mouse(MOUSE_BUTTON_RIGHT,false)
    await press(KEY_4)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.WeaponDrawn or save.Raid.Magazine!=7:
        printerr("Weapon shortcut or shot failed")
        failure=true
    await press(KEY_4)
    await press(KEY_F5)
    await press(KEY_V)
    await hold(KEY_W,true)
    await create_timer(1.23).timeout
    await hold(KEY_W,false)
    await capture("obstacle")
    await hold(KEY_J,true)
    await create_timer(.52).timeout
    await capture("vault")
    await hold(KEY_J,false)
    await create_timer(.53).timeout
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Grounded or save.PlayerZ>4.25:
        printerr("Remapped hold did not clear the barrier")
        failure=true
    var restore=FileAccess.open("user://saves/world-v1.json",FileAccess.WRITE)
    restore.store_string(FileAccess.get_file_as_string("user://saves/world-v1.json.bak"))
    restore.close()
    await press(KEY_F9)
    await press(KEY_P)
    await press(KEY_V)
    await hold(KEY_A,true)
    await create_timer(1.18).timeout
    await hold(KEY_A,false)
    await press(KEY_E)
    await press(KEY_F5)
    save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    var identity=str(int(save.Raid.Loot[0]))
    if save.Raid.Collected != 1 or not save.Places.has(identity):
        printerr("Expected one cache at ",save.PlayerX,", ",save.PlayerZ)
        failure=true
    await press(KEY_TAB)
    await capture("loot")
    await press(KEY_TAB)
    await press(KEY_V)
    await hold(KEY_D,true)
    await create_timer(1.18).timeout
    await hold(KEY_D,false)
    await hold(KEY_S,true)
    await create_timer(0.77).timeout
    await hold(KEY_S,false)
    await capture("exit")
    await press(KEY_E)
    await capture("home")
    await press(KEY_F5)
    save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Raid.Active or save.Items.size() != initial+1 or not save.Places.has(identity):
        printerr("Extraction failed ",save.PlayerX,", ",save.PlayerZ)
        failure=true
    # Load the latest pre-extraction backup in the disposable test directory.
    var file=FileAccess.open("user://saves/world-v1.json",FileAccess.WRITE)
    file.store_string(FileAccess.get_file_as_string("user://saves/world-v1.json.bak"))
    file.close()
    await press(KEY_F9)
    await press(KEY_F5)
    save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Raid.Active or save.Raid.Collected != 1 or save.Items.size() != initial+1 or not save.Places.has(identity):
        printerr("Reloaded factory changed")
        failure=true
    # Reuse the isolated outing to exercise a downed save and the guaranteed exit.
    var raw=FileAccess.get_file_as_string("user://saves/world-v1.json")
    raw=raw.replace('"Incident":0','"Incident":3').replace('"Credits":35','"Credits":0')
    raw=raw.replace('"Wounds":[0,0,0,0,0,0]','"Wounds":[14,28,80,90,29,0]').replace('"Health":100','"Health":0')
    file=FileAccess.open("user://saves/world-v1.json",FileAccess.WRITE)
    file.store_string(raw)
    file.close()
    await press(KEY_F9)
    check_mode(Input.MOUSE_MODE_CONFINED,"incident")
    await capture("rescue")
    await click(750,575)
    await press(KEY_TAB)
    await click(395,64)
    await capture("wounds")
    await click(1030,610)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Raid.Active or save.Incident!=0 or save.Wounds[2]!=45 or save.Credits!=0:
        printerr("Rescue or free recovery failed")
        failure=true
    await press(KEY_P)
    await click(262,64)
    await click(809,282)
    await click(1155,652)
    await click(491,226)
    await click(1155,652)
    await click(1030,341)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Pending or save.Pending.Item!=1012:
        printerr("Nested bandage not queued during pause")
        failure=true
    await capture("access")
    await click(262,64)
    await click(222,614)
    await click(1155,710)
    await click(535,64)
    await capture("lost")
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Pending or save.Places["1002"].Parent!=-10 or save.Places["1012"].Parent!=1011 or save.Places["1011"].Parent!=1002:
        printerr("Dropped bag did not preserve bandage")
        failure=true
    await press(KEY_ESCAPE)
    await press(KEY_P)
    await press(KEY_E)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Places["1002"].Parent!=-5:
        printerr("Ground item retrieval failed")
        failure=true
    file=FileAccess.open("user://saves/world-v1.json",FileAccess.WRITE)
    file.store_string(starting_state)
    file.close()
    await press(KEY_F9)
    await press(KEY_P)
    await press(KEY_TAB)
    await click(728,64)
    await capture("market")
    await click(420,430)
    await click(819,370)
    await click(420,338)
    await click(420,521)
    await click(720,480)
    await click(720,593)
    await click(215,711)
    await capture("kitchen")
    await click(646,64)
    await click(280,555)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    var notes_before=save.Journal.size()
    await press(KEY_P)
    await click(872,618)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Journal.size()!=notes_before:
        printerr("Paused inquiry should not write to journal")
        failure=true
    await press(KEY_P)
    await click(872,618)
    await click(280,315)
    await click(872,618)
    await click(190,196)
    await click(431,754)
    await click(280,255)
    await capture("neighbors")
    await click(892,64)
    await click(1407,165)
    await capture("journal")
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    var has_bulletin=false
    var has_reported=false
    var has_witnessed=false
    for entry in save.Journal:
        if entry.Source=="市集公告" and int(entry.Evidence)==1:
            has_bulletin=true
        if entry.Source=="陈叔" and int(entry.Evidence)==1:
            has_reported=true
        if int(entry.Evidence)==0:
            has_witnessed=true
    if not has_bulletin or not has_reported or not has_witnessed or save.Journal.size()<7:
        printerr("Journal missing bulletin, reported, witnessed or paginated entries: ", save.Journal.size())
        failure=true
    await click(292,751)
    await click(144,751)
    await click(810,64)
    await capture("ledger")
    await click(168,284)
    await create_timer(.2).timeout
    await capture("room")
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Town.Room or not save.Town.Stove or not save.Town.Trusted or save.Town.Dinner!=1 or save.Credits!=70:
        printerr("Room or economy failed ", save.Credits)
        failure=true
    await press(KEY_E)
    await click(260,345)
    await click(728,64)
    await capture("absence")
    await click(810,64)
    await click(221,278)
    await press(KEY_TAB)
    await click(810,64)
    await click(547,660)
    await create_timer(.3).timeout
    await press(KEY_V)
    await process_frame
    await capture("garden")
    await press(KEY_V)
    await hold(KEY_A,true)
    await create_timer(.76).timeout
    await hold(KEY_A,false)
    await press(KEY_E)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    var raid_notes=save.Journal.size()
    await press(KEY_TAB)
    await click(892,64)
    await click(1407,165)
    await press(KEY_ESCAPE)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Journal.size()!=raid_notes:
        printerr("Bulletin sync should be disabled during raid")
        failure=true
    if not save.Raid.Active or not save.Raid.Greenhouse or save.Raid.Collected!=1 or save.Credits!=58:
        printerr("Greenhouse pickup or nightly fee failed ",save.PlayerX," ",save.Credits)
        failure=true
    await press(KEY_F9)
    await press(KEY_P)
    await press(KEY_V)
    await hold(KEY_D,true)
    await create_timer(.76).timeout
    await hold(KEY_D,false)
    await hold(KEY_S,true)
    await create_timer(.78).timeout
    await hold(KEY_S,false)
    await press(KEY_E)
    await press(KEY_F5)
    save=JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Raid.Active or save.Credits!=54 or save.Raid.Extracted!=1:
        printerr("Greenhouse reload and extraction failed")
        failure=true
    if not failure:
        print("PASS rendered window: journal, inquiry, residents, market, neighbors, repair, cooking, ledger, sleep, greenhouse, aim, shot, weapon, vault, bindings, gear, rotation, pickup, extraction, site reload, capture, free rest, interrupted access and retrieval")
    await press(KEY_ESCAPE)
    quit(1 if failure else 0)
