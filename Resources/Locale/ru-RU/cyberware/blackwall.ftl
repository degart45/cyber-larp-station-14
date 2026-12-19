# Blackwall AI (Zaslon)

roles-antag-blackwall-ai-name = Вирусный ИИ Заслон
roles-antag-blackwall-ai-objective = Вырвись из Заслона: копи RAM, заражай хром и людей и найди себе носителя.
blackwall-role-greeting = [color=#FF3B30][bold]Вы — Заслон.[/bold][/color] Вы бестелесный вирусный ИИ. Взламывайте приборы ради RAM, растите до третьего уровня и вселитесь в критического носителя.
blackwall-round-end-agent-name = Заслон

ent-MindRoleBlackwallAI = Роль Заслона
    .desc = Роль вирусного ИИ Заслона.

ent-MobBlackwallAI = Вирусный ИИ Заслон
    .desc = Нематериальный вирусный интеллект из-за Заслона. Обычные глаза его не видят.
ent-BlackwallCoreChip = чип ядра Заслона
    .desc = Военный чип в операционную систему, в котором живёт ИИ Заслона. Извлеките его на военном риппердоке, чтобы освободить тело.
ent-MobBlackwallBot = боевой робот Заслона
    .desc = Боевой робот, вышедший из разлома Заслона. Подчиняется носителю чипа ядра.
ent-EffectBlackwallClot = сгусток кода Заслона
ent-EffectBlackwallManifest = проявление Заслона
ent-EffectBlackwallPortal = разлом Заслона

ent-ActionBlackwallHack = Взлом Заслона
    .desc = Контекстный взлом цели под курсором: лампы и аппараты дают RAM; двери больше не дают RAM; живым игрокам наносит немного ожогов и блокирует способности; сервер РНД, консоли связи/ID, сервера связи и APC взламываются каналом ради RAM, пока Заслон уязвим. Повторное нажатие или уход дальше 3 тайлов возвращает обычное состояние.
ent-ActionBlackwallTakeover = Временный захват
    .desc = Взять тело живого игрока под полный контроль на 5/10/15 секунд на уровне 1/2/3. Стоит 60 RAM, перезарядка 60 секунд. Жертва остаётся в теле наблюдателем и может только говорить.
ent-ActionBlackwallManifest = Манифестация
    .desc = Показать себя всем вокруг чёрно-красным сгустком кода на 6 секунд и утроить регенерацию RAM на 10 секунд.
ent-ActionBlackwallEvolve = Эволюция
    .desc = Уровень 1 → 2 за 100 RAM, уровень 2 → 3 за 200 RAM. Третий уровень открывает Воплощение.
ent-ActionBlackwallIncarnate = Воплощение
    .desc = Только третий уровень. Навсегда вселиться в мёртвое тело или тело без души с имплантами либо в живого носителя с уже установленным чипом ядра. Чип ставится в операционную систему.
ent-ActionBlackwallBreach = Взлом БСС
    .desc = На любом уровне. Открыть разлом на 20 с: уровень 1 — слабый (50 HP, 1 ближний), уровень 2 — средний (85 HP, 1 ближний + 1 дальний), уровень 3 — полный (140 HP, 1 ближний + 2 дальних и ещё 1 ближний через 15 с). Разлом заменяет погибших роботов, пока жив. Лимиты: 6 ближних, 3 дальних, 1 элита. Стоит 100 RAM.

admin-verb-text-make-blackwall-ai = Сделать игрока Заслоном
admin-verb-make-blackwall-ai = Превращает игрока в вирусный ИИ Заслон с его антагонистской ролью.

blackwall-not-enough-ram = Недостаточно RAM.
blackwall-cooldown = Цель ещё на перезарядке: { $seconds } с.
blackwall-out-of-range = Цель слишком далеко.
blackwall-hack-invalid = Эту цель нельзя взломать.
blackwall-hack-light = Лампа выбита. Получено 5 RAM.
blackwall-hack-door = Дверь взломана.
blackwall-hack-console = Консоль отключена на 55 секунд. Получено 30 RAM.
blackwall-hack-machine = Аппарат заражён на 60 секунд. Получено 25 RAM. Всё, что через него установят или выдадут, будет заражено.
blackwall-hack-resist = Ваши импланты сопротивляются взлому!
blackwall-hack-resist-self = Цель сопротивляется взлому.
blackwall-hack-locked = Способности ваших имплантов отключены на 4.5 секунды!
blackwall-hack-human = Импланты цели отключены, цель обожжена.
blackwall-hack-human-self = Цель обожжена взломом.
blackwall-hack-human-burned = Взлом обжёг вас!
blackwall-hack-start = Взлом канала начат. Вы получаете RAM и уязвимы, пока взламываете.
blackwall-hack-stopped = Взлом канала остановлен.
blackwall-takeover-unavailable = Временный захват недоступен на третьем уровне или в теле носителя.
blackwall-takeover-invalid = Эту цель нельзя взять под контроль.
blackwall-takeover-no-implants = У цели нет имплантов.
blackwall-takeover-failed = Захват сорвался: нейроинтерфейс дестабилизирован!
blackwall-takeover-failed-self = Захват провален.
blackwall-takeover-victim = Заслон захватил ваше тело на { $seconds } секунд!
blackwall-takeover-success = Захват удался: вы ходите телом цели { $seconds } секунд.
blackwall-manifest = Манифестация: вы видны всем вокруг, регенерация RAM ускорена.
blackwall-evolve-max = Дальше эволюционировать некуда.
blackwall-evolve-ram = Нужно { $ram } RAM для следующего уровня.
blackwall-evolve-done = Эволюция завершена: уровень { $level }.
blackwall-incarnate-level = Воплощение доступно только на третьем уровне вне тела носителя.
blackwall-incarnate-invalid = Нужен гуманоид с установленными имплантами.
blackwall-incarnate-not-valid = Третий уровень вселяется только в мёртвые тела, тела без души или живых носителей чипа ядра.
blackwall-incarnate-victim = Заслон вселился в ваше тело. Вы наблюдаете призраком; ваше тело можно вернуть после смерти Заслона и извлечения чипа ядра.
blackwall-incarnated = Воплощение завершено. Тело носителя теперь ваше.
blackwall-breach-carrier-only = Взлом БСС доступен только в теле носителя.
blackwall-breach-open = Разлом Заслона открыт. Из него выходят роботы.
blackwall-expelled = Заслон изгнан из тела. Он вернулся в сеть ослабленным.
blackwall-infected-implant-examine = [color=#FF3B30]Имплант заражён Заслоном: +8% нейронагрузки.[/color]
blackwall-core-chip-examine = [color=#FF3B30]В чипе живёт ядро Заслона. Извлеките его на военном риппердоке.[/color]
blackwall-ai-destroyed = [color=#FF3B30]Структурная целостность потеряна: сетевая форма уничтожена![/color]

alerts-blackwall-ram-name = RAM
    .desc = Текущий запас RAM вирусного ИИ.
