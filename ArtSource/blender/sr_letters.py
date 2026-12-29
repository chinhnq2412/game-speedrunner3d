"""Which letters may stand side by side on the key floor: the word lists, and the dealer that hands out the letters.

Used by sr_key_layout.py (deals) and sr_check_keys.py (reads the finished files again). No Blender, no numpy.

The rules are those of SURFACE_AND_CREW.md 2.3, a little stricter:
  1. an area has one fixed order, from its own seed; letters are dealt in the order of the key file;
  2. each block of 26 letters in that order holds the whole alphabet once;
  3. no letter comes again on a key that touches, or within 6.6 m, also across the border to the next area;
  4. no three neighbours of a row or a column follow a real keyboard or the alphabet, read from either side;
  5. no three or more neighbours of a row or a column read as a word: the lists of the design, the system's English dictionary
     (/usr/share/dict/words, every word of three letters and more), every Vietnamese syllable of three letters and more without its accents, and
     our list of rude or odd strings, which also holds for diagonals; from zone 4 on also across the border to the plazas;
  6. no O within 6.6 m of a key with the picture of the ring.
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sr_common as C  # noqa: E402

ABC = "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
NEAR = 6.6                                                      # metres: three keys
DICTIONARY = Path("/usr/share/dict/words")
LONGEST = 8

# Rude, unlucky or loaded strings in English and in Vietnamese without accents. Read from both sides, in rows, columns and diagonals.
# The list of the design (world._NO_WORDS) is added to it.
ODD = """ASS SEX FUK FUC FUX FCK FKN SHT DIE DIK DIC DIQ COK COC CUM CUN KUM TIT FAG GAY NIG KKK WTF STF POO PEE PIS BUM HOE HIV KYS KMS ISIS NAZI SSS JAP JEW GUN WAR
ORG ANL ANUS VAG VJJ XXX PRN BJS MILF THOT SLUT TARD RAPE RIP HEX SIN SAD BAD ILL COP PIG FAT UGLY OBEY SLAVE GOD ALLAH
LON LOL LOZ CAC KAC KAK CAK DIT DJT DMM DCM DKM DKMM VCL VKL VLL VLZ CLGT CLMM NGU CUT KUT DAI DEO DEK CHO XAU DUT DUS BUOI CHET CHEK CAVE DIEM DUC DAM DAMDANG
JAV STD LSD NSFW BDSM BBW DTF LMAO WTH SOB SIDA HCM VNCH
HUT THU CAI CON BOM MIN TANG CUOP GIET MAU BENH NGHEO THUA THOI HOI TOI TRUM SUC VAT KHON KHUNG DIEN HAN OCC PHO MOC VIT""".split()
# Two letters side by side that are common abuse in Vietnamese or English chats: only read from left to right, only in rows.
ODD_PAIRS = ("DM", "VL", "CL", "CU", "DU", "LZ", "FU", "KU", "BJ", "WC")


def vietnamese():
    """Every written Vietnamese syllable of three letters or more, without accents and with D for the barred D. Built from the spelling rules, so nothing is copied."""
    onsets = "B C CH D G GH GI H K KH L M N NG NGH NH P PH QU R S T TH TR V X".split() + [""]
    rhymes = """A AC ACH AI AM AN ANG ANH AO AP AT AU AY E EC EM EN ENG EO EP ET EU EENH ECH ENH I IA ICH IEC IEM IEN IENG IEP IET IEU IM IN INH IP IT IU
    O OA OAC OACH OAI OAM OAN OANG OANH OAO OAT OAY OC OE OEN OEO OET OI OM ON ONG OP OT OONG U UA UAN UANG UAT UAY UC UE UECH UENH UI UM UN UNG UO UOC UOI UOM UON UONG UOP UOT UOU UP UT UU UY UYA UYCH UYEN UYET UYNH UYT UYU
    Y YEM YEN YET YEU""".split()
    return {o + r for o in onsets for r in rhymes if len(o + r) >= 3}


class Words:
    """The question the dealer and the check ask: may these letters stand in a line?"""

    def __init__(self):
        no, three, four, _, rows = C.design_constants("world", "_NO_WORDS", "_WORDS3", "_WORDS4", "ABC", "_REAL_ROWS")
        self.odd = {w for w in (*ODD, *no) if len(w) >= 3}
        both = {w[::-1] for w in self.odd}
        self.odd |= both
        self.keyboard = {r[i:i + 3] for r in rows for i in range(len(r) - 2)}
        self.keyboard |= {w[::-1] for w in self.keyboard}
        english = set(three) | set(four)
        self.dictionary = 0
        if DICTIONARY.exists():
            for w in DICTIONARY.read_text(encoding="utf-8").split():
                if 3 <= len(w) <= LONGEST and w.isascii() and w.isalpha():
                    english.add(w.upper())
                    self.dictionary += 1
        self.english = english | {w[::-1] for w in english}
        self.vietnamese = {w for w in vietnamese() if len(w) <= LONGEST}
        self.banned = self.odd | self.keyboard | self.english | self.vietnamese

    def faults(self, text, line="row"):
        """Forbidden strings inside a line of neighbours, read from the left (row) or from the far end to the near one and back (column)."""
        out = []
        for i in range(len(text)):
            if line == "row" and text[i:i + 2] in ODD_PAIRS:
                out.append(text[i:i + 2])
            for n in range(3, min(LONGEST, len(text) - i) + 1):
                w = text[i:i + n]
                if w in (self.odd if line == "diagonal" else self.banned):
                    out.append(w)
        return out


RING_LOOKS_LIKE = "O"                                           # the picture of the ring must not have this letter near it, or it reads as a letter itself


def deal(keys, lines, words, seed, fixed=(), beside=()):
    """Letters for the keys of one area.

    keys: [(m, u)] of the ordinary keys in file order. lines: [(kind, [key numbers], closed?)], neighbours in reading order. fixed: [(m, u, letter)] of the
    areas on both sides, and of the ring keys. beside: letters of keys of those areas that also stand in the lines; their numbers follow those of keys.
    Returns a list of letters. Each block of 26 is solved by itself; a block without an answer throws the block before it away.
    """
    n = len(keys)
    close = [[] for _ in range(n)]
    for i in range(n):
        for j in range(i):
            if (keys[i][0] - keys[j][0]) ** 2 + (keys[i][1] - keys[j][1]) ** 2 < NEAR ** 2:
                close[i].append(j); close[j].append(i)
    taken = [{c for m, u, c in fixed if (m - keys[i][0]) ** 2 + (u - keys[i][1]) ** 2 < NEAR ** 2} for i in range(n)]
    seats = [[] for _ in range(n)]                              # (line, place) of every key
    for q, (_, members, _) in enumerate(lines):
        for p, i in enumerate(members):
            if i < n:
                seats[i].append((q, p))
    letter = [None] * n + list(beside)
    rng = random.Random(f"speed-runner letters {seed}")

    def fits(i, c):
        if c in taken[i] or any(letter[j] == c for j in close[i]):
            return False
        for q, p in seats[i]:
            kind, members, closed = lines[q]
            size = len(members)
            left, right = [], []
            for step, side in ((-1, left), (1, right)):
                k = p + step
                while len(side) < LONGEST and (closed or 0 <= k < size) and letter[members[k % size]] is not None and members[k % size] != i:
                    side.append(letter[members[k % size]]); k += step
            text = "".join(reversed(left)) + c + "".join(right)
            at = len(left)
            for a in range(max(0, at - LONGEST + 1), at + 1):
                if kind == "row" and a >= at - 1 and text[a:a + 2] in ODD_PAIRS:
                    return False
                for b in range(max(a + 3, at + 1), min(len(text), a + LONGEST) + 1):
                    if text[a:b] in (words.odd if kind == "diagonal" else words.banned):
                        return False
        return True

    def solve(block, budget=4000):
        """Fill one block with 26 different letters: always the seat with the fewest letters left, letters in random order."""
        free, bag, count = list(block), list(ABC), [0]

        def go():
            count[0] += 1
            if count[0] > budget:
                return False
            if not free:
                return True
            best, options = None, None
            for i in free:
                can = [c for c in bag if fits(i, c)]
                if options is None or len(can) < len(options):
                    best, options = i, can
                    if not can:
                        return False
            rng.shuffle(options)
            free.remove(best)
            for c in options:
                letter[best] = c; bag.remove(c)
                if go():
                    return True
                letter[best] = None; bag.append(c)
            free.append(best)
            return False
        if go():
            return True
        for i in block:
            letter[i] = None
        return False

    blocks = [range(a, min(a + 26, n)) for a in range(0, n, 26)]
    b = tries = 0
    while b < len(blocks):
        if solve(blocks[b]):
            b += 1
            continue
        tries += 1
        if tries > 200:
            raise RuntimeError(f"no letter order found for block {b}")
        b = max(0, b - 1)                                       # another draw of the block before it
        for i in blocks[b]:
            letter[i] = None
    return letter[:n]
