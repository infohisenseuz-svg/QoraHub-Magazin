# 1.16 «Надёжность» (audit 2026-11-25, owner chose «всё сразу»): server clock check, weekly trial restore of a copy.
P = {
    "Alert.ServerClockAhead": ("Часы компьютера администратора спешат на {0} мин. Параметры Windows → Время и язык → «Установить время автоматически» = Вкл, часовой пояс Ташкент. Иначе сессии и подписка считаются неверно.",
                               "Administrator kompyuterining soati {0} daq. oldinda. Windows sozlamalari → Vaqt va til → «Vaqtni avtomatik o‘rnatish» = Yoqilgan, vaqt mintaqasi Toshkent. Aks holda seanslar va obuna noto‘g‘ri hisoblanadi."),
    "Alert.ServerClockBehind": ("Часы компьютера администратора отстают на {0} мин. Параметры Windows → Время и язык → «Установить время автоматически» = Вкл, часовой пояс Ташкент. Иначе сессии и подписка считаются неверно.",
                                "Administrator kompyuterining soati {0} daq. orqada. Windows sozlamalari → Vaqt va til → «Vaqtni avtomatik o‘rnatish» = Yoqilgan, vaqt mintaqasi Toshkent. Aks holda seanslar va obuna noto‘g‘ri hisoblanadi."),
    "Alert.BackupRestoreFailed": ("Пробное восстановление резервной копии не удалось: {0}. Копии могут не помочь при поломке — напишите разработчику.",
                                  "Zaxira nusxani sinov tiklash muvaffaqiyatsiz: {0}. Buzilganda nusxalar yordam bermasligi mumkin — dasturchiga yozing."),
}
