round-end-summary-window-player-manifest-search = Search by character name, role or ckey
round-end-manifest-no-results = No players found
round-end-manifest-observer = Observer
round-end-manifest-unknown-name = Unknown
round-end-summary-window-player-name-role =
    { "[bold]" }[color={$color}]{$name}[/color][/bold] [color=lightgray]as the {$role}, played by {$player}.[/color]
round-end-summary-window-last-words = [italic][color=darkgray]“{ $lastWords }”[/color][/italic]
round-end-summary-window-death-unknown = Their body could not be found.
round-end-manifest-dead = They died.
round-end-summary-window-death =
    They died a { $severity ->
        [catastrophic] catastrophic
        [devastating] devastating
        [agonizing] long and agonizing
        [painful] painful
        [brutal] brutal
       *[tragic] tragic
    } death { $type ->
        [Brute] from their wounds.
        [Burn] from physical damage.
        [Toxin] from poisoning.
        [Airloss] from lack of oxygen.
        [Genetic] from cellular damage.
        [OrganFailure] from organ failure.
        [Immaterial] from supernatural forces.
       *[other] under mysterious circumstances.
    }
