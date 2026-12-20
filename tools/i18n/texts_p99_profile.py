# 0.99 R-GAME-PROFILE: a game in another Windows account's personal folder (owner 2026-11-15: CS 1.6 on the admin's desktop
# did not start in the Shell).
P = {
    "LaunchProblem.path_in_user_profile": (
        "Игра лежит в личной папке пользователя Windows (C:\\Users\\…, например на рабочем столе). Клиентская учётная запись туда не заходит, поэтому в Shell игра не запускается.",
        "O‘yin Windows foydalanuvchisining shaxsiy papkasida (C:\\Users\\…, masalan ish stolida). Mijoz hisobi u yerga kira olmaydi, shuning uchun Shell’da o‘yin ishga tushmaydi."),
    "LaunchFix.path_in_user_profile": (
        "На этом ПК перенесите папку игры из C:\\Users\\… в C:\\Games (например C:\\Games\\CS 1.6) и укажите новый путь в админке (или пересоздайте ярлык в C:\\QoraHubGames).",
        "Shu kompyuterda o‘yin papkasini C:\\Users\\… dan C:\\Games ga ko‘chiring (masalan C:\\Games\\CS 1.6) va admin panelda yangi yo‘lni ko‘rsating (yoki C:\\QoraHubGames dagi yorliqni qayta yarating)."),
    "Games.InProfileWarn": (
        "Путь «{0}» — в личной папке пользователя Windows «{1}». Клиенты не смогут запустить игру из Shell. Перенесите игру, например, в C:\\Games и укажите новый путь.",
        "«{0}» yo‘li Windows foydalanuvchisi «{1}» ning shaxsiy papkasida. Mijozlar o‘yinni Shell’dan ishga tushira olmaydi. O‘yinni masalan C:\\Games ga ko‘chiring va yangi yo‘lni ko‘rsating."),
    "Scan.InProfile": (
        "в личной папке «{0}» — не запустится, перенесите в C:\\Games",
        "«{0}» shaxsiy papkasida — ishga tushmaydi, C:\\Games ga ko‘chiring"),
}
DYN = ["LaunchProblem.path_in_user_profile", "LaunchFix.path_in_user_profile"]
