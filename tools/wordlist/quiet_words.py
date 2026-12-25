# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""The words Baffleword accepts from a player but never asks for.

They are ordinary entries of the tournament list, so tracing one scores and results list them. The game never sets
one as a hint, a Golden Word or a riddle. The online service also refuses them in player
names and chat (server/tools/build_data.py).
"""

from __future__ import annotations

import re


def _words(s: str) -> frozenset[str]:
    return frozenset(s.split())


TIER1_SLURS = _words(
    # racial / ethnic / national
    """
    abo abos asiatic asiatics beaner beaners binghi binghis blackie blackies blacky
    bohunk bohunks boche boches
    bosche bosches boong boongs bogtrotter bogtrotters bogtrotting bogtrottings chinaman
    chinamen chinkie chinkies coloreds coloureds coon coons coonass coonasses dago
    dagoes dagos darkey darkeys darkie darkies darky eyetie eyeties ginzo ginzoes ginzos
    gippo gippos gippy gippies gyppo gyppos gyppy gyppie gyppies golliwog golliwogs
    golliwogg golliwoggs gollywog gollywogs gook gooks gookie gooky greaseball greaseballs honkey honkeys honkie
    honkies honky hunkey hunkeys hunkie hunkies hymie hymies injun injuns jap japs jew jews
    jewed jewing jewboy jewboys jigaboo jigaboos kaffir kaffirs kike kikes kraut krauts
    lubra lubras mick micks munt munts muntu muntus negress negresses negro negroes negroid
    negroidal negroids negroness negronesses nigga niggas niggaz nitchie nitchies ofay
    ofays paki pakis picaninny picaninnies piccanin piccanins piccaninny piccaninnies
    pickaninny pickaninnies polack polacks raghead ragheads redskin redskins sambo sambos
    sheeney sheeneys sheenie sheenies sheeny shvartse shvartses shvartze shvartzes
    schvartze schvartzes schwartze schwartzes skimo skimos slanteye slanteyes spearchucker
    spearchuckers spic spics spick spicks spik spiks squarehead squareheads squaw squaws
    squawman squawmen towelhead towelheads wetback wetbacks wigger wiggers wigga wiggas wog
    wogs woggish wop wops wopped wopping yid yids zipperhead zipperheads tommed tomming
    """
    # religious
    """
    campbellite campbellites papist papists papistic papistical papistically papistries
    papistry papism papisms papish papishes papisher papishers popish popishly popishness
    popishnesses popery poperies romish romishly romishness romishnesses mammetry
    mammetries maumetry maumetries mawmetry mawmetries jesuit jesuits jesuitic jesuitical
    jesuitically jesuitism jesuitisms jesuitry jesuitries christer christers moonie moonies
    """
    # sexual orientation / gender identity
    """
    bulldyke bulldykes bulldike bulldikes dykey dykier dykiest dikey dikier dikiest
    faggier faggiest faggotries faggotry faggoty faggy lesbo lesbos les leses lez lezes
    lezz lezzes lezzie lezzies lezzy nance nances nancy nancies nancys nancified poofter
    poofters pooftah pooftahs poofier poofiest poofy pouftah pouftahs poufter poufters
    poove pooves poovery pooveries poovy poovier pooviest woofter woofters shirtlifter
    shirtlifters shemale shemales
    """
    # disability
    """
    spaz spazz spazzes spazzed spazzing spazzy
    """
)
TIER1_PATTERNS = (re.compile(r"^nigger"),)

TIER2_DUAL_USE = _words(
    """
    chink chinks fag fags faggot faggots fagot fagots dyke dykes homo homos poof poofs
    tranny trannies
    trannie retard retards retarded mongol mongols mongolian mongolians mongoloid mongoloids
    mongolism mongolisms gyp gyps gypped gypping welsh welshed welsher welshers welshes
    welshing welch welched welcher welchers welches welching hebe hebes kafir kafirs coolie
    coolies cooly orientals pom poms pommy pommie pommies gringo gringos gringa gringas haole
    haoles goy goys goyim goyish goyisch shiksa shiksas shicksa shicksas shikse shikses
    shikseh shiksehs shegetz sheygets shkotzim whitey whiteys whitie whities whity
    peckerwood peckerwoods okie okies paleface palefaces buckra buckras gub gubs gubbah
    gubbahs spag spags kanaka kanakas midget midgets crip crips greaser greasers mulatto
    mulattoes mulattos octoroon octoroons quadroon quadroons jewfish jewfishes nellie nellies
    nelly oreo oreos chinky chinkier chinkiest mong mongs renig renigs renigged renigging
    blackamoor blackamoors
    retardate retardates gypper gyppers gypster gypsters oldsquaw oldsquaws squawfish
    squawfishes squawroot squawroots negrophile negrophiles negrophilism negrophilisms
    negrophobe negrophobes negrophobia negrophobias niggard niggards niggardly
    niggardliness niggardlinesses niggarded niggarding shylock shylocks shylocked
    shylocking
    """
)

TIER3_STRONG = _words(
    """
    shit shits shitted shitting shat shite shites shited shiting shitty shittier shittiest
    shittiness shittinesses shithead shitheads shithole shitholes shitless shitlist
    shitlists shitload shitloads shitkicker shitkickers shitfaced bullshit bullshits
    bullshitted bullshitter bullshitters bullshitting bullshittings bullshat horseshit
    horseshits chickenshit chickenshits dipshit dipshits apeshit ratshit gobshite gobshites
    cunt cunts cocksucker cocksuckers cocksucking cockteaser cockteasers twat twats asshole
    assholes arsehole arseholes wank wanks wanked wanking wanker wankers wanky wankier
    wankiest jism jisms jissom jissoms gism gisms jizz jizzes blowjob blowjobs clit clits cum
    cums cummed poontang poontangs quim quims minge minges dickhead dickheads fugly fuglier
    fugliest bumsucker bumsuckers bumsucking bumsuckings slut sluts slutty sluttier
    sluttiest whore whores whored whoring shitwork shitworks milf milfs handjob handjobs
    cumming hos
    """
)
TIER3_PATTERNS = (re.compile(r"fuck"),)


def is_quiet(word: str) -> bool:
    """Whether the game should accept this lowercase word without ever asking for it."""
    return (
        word in TIER1_SLURS
        or word in TIER2_DUAL_USE
        or word in TIER3_STRONG
        or any(pattern.search(word) for pattern in (*TIER1_PATTERNS, *TIER3_PATTERNS))
    )
