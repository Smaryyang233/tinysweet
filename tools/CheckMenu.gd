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
    await click(433,451)
    await press(KEY_J)
    await capture("changed")
    await press(KEY_ESCAPE)
    await press(KEY_ESCAPE)
    await click(268, 408)
    check_mode(Input.MOUSE_MODE_CAPTURED,"game")
    await capture("play")
    await press(KEY_TAB)
    check_mode(Input.MOUSE_MODE_CONFINED,"panel")
    await capture("panel")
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
    await hold(KEY_W,true)
    await create_timer(3.3).timeout
    await hold(KEY_W,false)
    await capture("gate")
    await press(KEY_E)
    await create_timer(0.3).timeout
    await capture("factory")
    await press(KEY_F5)
    var save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Raid.Active:
        printerr("Expected to reach the factory by walking to the vault")
        failure=true
    await hold(KEY_A,true)
    await create_timer(1.18).timeout
    await hold(KEY_A,false)
    await press(KEY_E)
    await press(KEY_F5)
    save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if save.Raid.Collected != 1:
        printerr("Expected one cache at ",save.PlayerX,", ",save.PlayerZ)
        failure=true
    await press(KEY_TAB)
    await capture("loot")
    await press(KEY_TAB)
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
    if save.Raid.Active or save.Items.size() != 1002:
        printerr("Extraction failed ",save.PlayerX,", ",save.PlayerZ)
        failure=true
    # Load the latest pre-extraction backup in the disposable test directory.
    var file=FileAccess.open("user://saves/world-v1.json",FileAccess.WRITE)
    file.store_string(FileAccess.get_file_as_string("user://saves/world-v1.json.bak"))
    file.close()
    await press(KEY_F9)
    await press(KEY_F5)
    save = JSON.parse_string(FileAccess.get_file_as_string("user://saves/world-v1.json"))
    if not save.Raid.Active or save.Raid.Collected != 1 or save.Items.size() != 1001:
        printerr("Reloaded factory changed")
        failure=true
    if not failure:
        print("PASS rendered window: bindings, vault, pickup, extraction, site reload")
    await press(KEY_ESCAPE)
    quit(1 if failure else 0)
