round-end-summary-window-player-manifest-search = Поиск по имени персонажа, роли или ckey
round-end-manifest-no-results = Игроки не найдены
round-end-manifest-observer = Наблюдатель
round-end-manifest-unknown-name = Неизвестный
round-end-summary-window-player-name-role =
    { "[bold]" }[color={$color}]{$name}[/color][/bold] [color=lightgray]в роли «{$role}», играл {$player}.[/color]
round-end-summary-window-last-words = [italic][color=darkgray]«{ $lastWords }»[/color][/italic]
round-end-summary-window-death-unknown = Тело не найдено.
round-end-manifest-dead = Персонаж погиб.
round-end-summary-window-death =
    { $severity ->
        [catastrophic] Чудовищная
        [devastating] Ужасная
        [agonizing] Мучительная
        [painful] Болезненная
        [brutal] Жестокая
       *[tragic] Трагическая
    } смерть { $type ->
        [Brute] от ран.
        [Burn] от физических повреждений.
        [Toxin] от отравления.
        [Airloss] от нехватки кислорода.
        [Genetic] от клеточных повреждений.
        [OrganFailure] от отказа внутренних органов.
        [Immaterial] от потусторонних сил.
       *[other] при загадочных обстоятельствах.
    }

damage-group-immaterial = Потусторонние
