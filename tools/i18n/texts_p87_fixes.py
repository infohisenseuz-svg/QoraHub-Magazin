# 0.87: fixes after the owner's full admin check (checklist 0.85).
P = {
    # R-SHOP-TAB-6: cancel a «оплата позже» session with goods on the bill — the time is cancelled, the goods are paid
    "Places.CancelGoods": ("Время отменится. Товары в счёте уже выданы — их нужно оплатить: {0} сум.",
                           "Vaqt bekor qilinadi. Hisobdagi tovarlar allaqachon berilgan — ular uchun to‘lash kerak: {0} so‘m."),
    "Places.CancelAndPayGoods": ("Отменить время и взять за товары {0} сум", "Vaqtni bekor qilish va tovarlar uchun {0} so‘m olish"),
    "Error.tab_payment_required": ("В счёте есть товары — выберите, как за них платят.", "Hisobda tovarlar bor — ular qanday to‘lanishini tanlang."),
    # checklist 8-6: «В счёт ПК» is always visible in «Магазин»
    "Shop.TabNoGuests": ("сейчас никто не играет на «Оплате позже»", "hozir hech kim «Keyin to‘lash» bilan o‘ynamayapti"),
}
