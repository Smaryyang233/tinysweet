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
    await press(KEY_ESCAPE)
    quit(1 if failure else 0)
