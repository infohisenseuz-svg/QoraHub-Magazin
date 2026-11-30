# 1.0.0 R-GAME-ADMIN: «Запускать с правами администратора» for chosen games (owner 2026-11-15).
P = {
    "Games.RunAsAdmin": (
        "Запускать с правами администратора",
        "Administrator huquqlari bilan ishga tushirish"),
    "Games.RunAsAdminHint": (
        "Только для игр, которые без прав администратора не работают. Обычно не нужно: QoraHub сам запускает такие игры с правами клиента.",
        "Faqat administrator huquqisiz ishlamaydigan o‘yinlar uchun. Odatda kerak emas: QoraHub bunday o‘yinlarni o‘zi mijoz huquqlari bilan ishga tushiradi."),
    "Games.RunAsAdminWarn": (
        "Опасно: игра получит полный доступ к ПК. Если в игре вирус, он заразит весь компьютер и QoraHub. Включайте только для чистой игры из надёжного источника, проверенной антивирусом. Командная строка, PowerShell, проводник, редактор реестра и диспетчер задач из такой игры закрываются сразу.",
        "Xavfli: o‘yin kompyuterga to‘liq kirish huquqini oladi. O‘yinda virus bo‘lsa, butun kompyuter va QoraHub zararlanadi. Faqat ishonchli manbadan olingan va antivirusda tekshirilgan toza o‘yin uchun yoqing. Bunday o‘yindan ochilgan buyruqlar satri, PowerShell, provodnik, reestr muharriri va vazifalar dispetcheri darhol yopiladi."),
    "Games.RunAsAdminScript": (
        "Для .bat / .cmd права администратора не даются — укажите сам .exe игры.",
        ".bat / .cmd uchun administrator huquqi berilmaydi — o‘yinning o‘z .exe faylini ko‘rsating."),
    "Games.AdminBadge": ("Админ", "Admin"),
    "LaunchProblem.admin_start_failed": (
        "Включено «Запускать с правами администратора», но Windows не дала запустить игру с этими правами.",
        "«Administrator huquqlari bilan ishga tushirish» yoqilgan, lekin Windows o‘yinni bu huquqlar bilan ishga tushirmadi."),
    "LaunchFix.admin_start_failed": (
        "Перезагрузите этот ПК и попробуйте ещё раз. Если не помогло — выключите у игры «Запускать с правами администратора» и пришлите файл C:\\ProgramData\\QoraHub\\Agent\\logs\\agent-<дата>.log с этого ПК.",
        "Shu kompyuterni qayta ishga tushiring va yana urinib ko‘ring. Yordam bermasa — o‘yinda «Administrator huquqlari bilan ishga tushirish»ni o‘chiring va shu kompyuterdan C:\\ProgramData\\QoraHub\\Agent\\logs\\agent-<sana>.log faylini yuboring."),
}
DYN = ["LaunchProblem.admin_start_failed", "LaunchFix.admin_start_failed"]
