"""The chart's small naming language. It has a Greek-island sound and is wholly invented.

A name is a describing root, a thing root and sometimes an ending; its plain-word meaning is read
straight off the two roots: dyr + ysa = Dyrysa, "the Unanswered Isles".
Names that match a real place or one from a book, film or game are thrown back and made again.
"""
DESC = {
    'khal': 'grey', 'mor': 'still', 'ves': 'far', 'ith': 'old', 'oul': 'drowned', 'tam': 'low', 'ker': 'broken',
    'sen': 'pale', 'dyr': 'unanswered', 'phal': 'bright', 'oly': 'last', 'eph': 'thin', 'zar': 'burnt',
    'lim': 'patient', 'net': 'salt', 'thou': 'hollow', 'ag': 'bitter', 'myr': 'listening', 'eis': 'unlit', 'pse': 'borrowed',
}
THING = {
    'ane': ('wind', 'winds'), 'thes': ('mist', 'mists'), 'lyr': ('reef', 'reefs'), 'kor': ('stone', 'stones'),
    'ysa': ('isle', 'isles'), 'dra': ('tooth', 'teeth'), 'ombe': ('door', 'doors'), 'ene': ('sister', 'sisters'),
    'okh': ('lamp', 'lamps'), 'ari': ('song', 'songs'), 'ume': ('sleeper', 'sleepers'), 'ath': ('hand', 'hands'),
    'oura': ('well', 'wells'), 'ipe': ('step', 'steps'), 'akhe': ('shoulder', 'shoulders'), 'onde': ('hearth', 'hearths'),
    'yle': ('wood', 'woods'), 'emn': ('harbour', 'harbours'), 'ossa': ('word', 'words'), 'ikhe': ('thread', 'threads'),
}
END = ['', '', '', 's', 'os', 'a', 'is', 'on', 'e']
# real islands and towns, and names from well-known invented worlds, that short roots could stumble on
BANNED = set('''naxos paros samos kos ios milos thera lesbos chios delos syros tinos andros kea rhodes crete ithaca ithaka
zante corfu hydra poros aegina skyros lemnos thasos patmos leros kalymnos symi tilos karpathos kasos amorgos sifnos serifos
kythnos kimolos folegandros sikinos anafi mykonos santorini ikaria gont roke havnor atuan selidor pendor osskil karego enlad
way iffish astowell hur paln lorbanery obehol wathort mordor gondor rohan numenor valinor beleriand arnor erebor moria narnia
westeros essos braavos valyria hyrule tamriel skyrim morrowind azeroth'''.split())
REGION = {                      # each region keeps a thing root that suits it; the describing root is drawn
    'high': 'akhe', 'cinder': 'dra', 'woods': 'yle', 'home': 'onde', 'shoals': 'lyr', 'mist': 'thes', 'mainland': 'kor', 'edge': 'ossa',
}
REGION_DESC = {'cinder': 'zar', 'mist': 'dyr', 'shoals': 'tam', 'home': 'lim', 'high': 'khal', 'woods': 'myr', 'mainland': 'ves'}


def join(a, b, end=''):
    if a[-1] in 'aeiouy' and b[0] in 'aeiouy': b = 'n' + b      # a glide between two vowels
    if a[-1] == b[0]: b = b[1:]
    s = a + b
    if end and s[-1] in 'aeiouy' and end[0] in 'aeiouy': end = end[1:] if len(end) > 1 else ''
    return (s + end).capitalize()


class Namer:
    def __init__(self, rng):
        self.rng = rng; self.used = set()

    def _make(self, d, t, plural=False, end=''):
        name = join(d, t, end)
        return name, 'the %s %s' % (DESC[d], THING[t][1 if plural else 0])

    def fixed(self, d, t, plural=False):
        n = self._make(d, t, plural); self.used.add(n[0].lower()); return n

    def island(self):
        ds, ts = sorted(DESC), sorted(THING)
        for _ in range(200):
            d = ds[self.rng.randint(len(ds))]; t = ts[self.rng.randint(len(ts))]
            n = self._make(d, t, False, END[self.rng.randint(len(END))])
            k = n[0].lower()
            if k in self.used or k in BANNED or any(b in k for b in BANNED if len(b) > 4): continue
            self.used.add(k); return n
        return self._make('oly', 'ysa')

    def region(self, kind):
        d = REGION_DESC.get(kind) or sorted(DESC)[self.rng.randint(len(DESC))]
        n = self._make(d, REGION[kind], True)
        self.used.add(n[0].lower())
        return n
