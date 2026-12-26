extends SceneTree

func _initialize():
    var path = OS.get_environment("TINYSWEET_NOTICES")
    var notices = FileAccess.open(path, FileAccess.WRITE)
    notices.store_line("Godot Engine " + Engine.get_version_info().string)
    notices.store_line(Engine.get_license_text())
    for component in Engine.get_copyright_info():
        notices.store_line(component.name)
        for part in component.parts:
            for author in part.copyright:
                notices.store_line("Copyright " + author)
            notices.store_line(part.license)
    var licenses = Engine.get_license_info()
    for key in licenses:
        notices.store_line(key)
        notices.store_line(licenses[key])
    notices.close()
    quit()
