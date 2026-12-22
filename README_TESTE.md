# Alibi — Teste shtese

Grupi 6 · Zhvillimi i lojerave · 22/12/2026

Keto tri teste nuk jane ne PBT1–PBT4 as ne GDD. Testimi zyrtar aty eshte T01–T10 dhe
R01–R13. Keto i shtuam vete sepse loja tani publikohet ne web (Unity Play) dhe tri pyetje
mbeten pa pergjigje: a ruhet progresi ne browser, a mbahet loja nen ngarkese, dhe sa lehte
mund te manipulohet nga lojtari.

Testuar kunder commit-it `269d4d1` ne branch-in `feature/final`.

## Metoda dhe kufizimet

Duhet thene qarte cfare u ekzekutua dhe cfare jo:

| Testi | Si u krye |
|---|---|
| 1 · Persistenca | Analize statike e kodit + procedure manuale per ta provuar ne browser |
| 2 · Stress | **I ekzekutuar** — model Python mbi te dhenat reale te `LevelCards.cs` |
| 3 · PEN | Analize statike e kodit dhe e build-it WebGL |

Kodi C# nuk u kompilua dhe nuk u ekzekutua ne Unity. Test 2 ndertoi nje model te grafit te
viles dhe te tabelave te se vertetes direkt nga `LevelCards.cs`, dhe i kontrolloi rregullat
mbi ato te dhena. Pra validon **te dhenat e kartave**, jo implementimin e `CspSolver.cs`.
Per ate duhen testet EditMode qe i kemi tashme.

Skripta: `tools/alibi_tests.py`. Ekzekutohet me `python3 alibi_tests.py`.

---

## Test 1 — A ruhet sesioni ne browser

Loja nuk ka server. I gjithe progresi shkon ne `PlayerPrefs`. Ne WebGL, Unity i ruan ato ne
**IndexedDB** te browser-it, nen nje emer qe del nga `companyName` dhe `productName`
(te projektit tone: `DefaultCompany` / `AlibiUnity`).

### Celesat qe ruhen

| Celesi | Shkruhet nga | Permbajtja |
|---|---|---|
| `alibi_card_<n>_won` | `AlibiFlow.RecordWin` | 1 nese karta eshte fituar |
| `alibi_card_<n>_stars` | `AlibiFlow.RecordWin` | 0–3 yje, vetem nese jane me shume se me pare |
| `alibi_story_intro` | `AlibiFlow.MarkStory` | introja eshte pare |
| `alibi_story_after<n>` | `AlibiFlow.MarkStory` | kalimi pas kartes n eshte pare |
| `alibi_unlock_all` | `AlibiFlow.UnlockAll` | debug switch — i hap te gjitha kartat |
| `alibi_tutorial_k1_done` | `FTUEController` | tutoriali eshte mbaruar |
| `alibi_intro_seen` | `IntroVideo` | i vjeter, nuk perdoret me |
| `alibi_ftue_menu`, `alibi_ftue_card1` | `FTUEController` | te vjeter, vetem fshihen |
| `alibi_card`, `alibi_newcase` | `MainMenuController` | kalojne gjendjen mes skenave |

`PlayerPrefs.Save()` thirret pas cdo shkrimi. Kjo eshte e rendesishme ne WebGL: pa te,
IndexedDB nuk shkarkohet ne disk dhe progresi humbet kur mbyllet tab-i.

### Procedura manuale

1. Hap lojen ne Unity Play, mbaro Karten 1.
2. Mbyll tab-in plotesisht.
3. Hape perseri te njejten link, te njejti browser. **Pritet:** Karta 2 e hapur, yjet e Kartes 1 te ruajtur, introja nuk luhet perseri.
4. Hape ne nje browser tjeter ose ne dritare incognito. **Pritet:** gjithcka nga fillimi.
5. Browser → Settings → Clear site data per `play.unity.com`, rikthehu. **Pritet:** gjithcka nga fillimi.

Hapi 4 dhe 5 nuk jane bug. Kjo eshte sjellja normale e IndexedDB: te dhenat jane per
nje origin, nje browser, nje profil.

### Gjetje

Progresi **nuk kalon** mes pajisjeve e as mes browser-ave. Nese dikush e luan ne laptop dhe
pastaj ne telefon, fillon nga e para. Per nje projekt semestri kjo eshte ne rregull, por duhet
ditur para prezantimit: mos e hap demon ne incognito nese do te tregosh Karten 5.

---

## Test 2 — Stress test

Tri kontrolle, te gjitha te ekzekutuara mbi te dhenat reale.

### 2a. Validimi i kartave

Per secilen karte u kontrollua: cdo i dyshuar ka saktesisht nje dhome per cdo ore (R01), cdo
levizje respekton grafin e fqinjeve (R02), dhe fajtori ndodhet vertet ne vendkrim ne oren e
krimit (R09).

| Karta | R01 | R02 | R09 | Dikush tjeter ne vendkrim |
|---|---|---|---|---|
| 1 | OK | N/A (`useGraph=false`) | OK — Drita @ Biblioteka | jo |
| 2 | OK | OK | OK — Elmazi @ Korridor | jo |
| 3 | OK | OK | OK — Elmazi @ Biblioteka | jo |
| 4 | OK | OK vetem me kalimin e fshehte | OK — Fatmiri @ Zyra | jo |
| 5 | OK | OK | OK — Blerimi @ Bodrum | jo |

Te pesta kartat kalojne. Asnje karte nuk ka nje te dyshuar te dyte ne vendkrim ne oren e
krimit, pra zgjidhja eshte unike edhe ne nivel te te dhenave.

**Karta 4 del ndryshe dhe eshte me qellim.** Rruga e Fatmirit ka levizjen
`Biblioteka → Zyra` ne oren 21:00. Ai skaj nuk ekziston ne grafin normal — eshte kalimi i
fshehte. Pra derisa lojtari nuk e gjen kalimin me "Kerko dhomen", levizja e fajtorit duket e
pamundur dhe ai duket i pafajshem. Kjo eshte pikerisht R13 dhe tregon se Karta 4 eshte e
pazgjidhshme pa e gjetur kalimin. Teste e konfirmoi, nuk eshte bug.

### 2b. Madhesia e hapesires se kerkimit

Sa rruge te vlefshme ka nje person i vetem neper graf, dhe sa konfigurime ka i gjithe rasti:

| Karta | Dhoma | Ore | Te dyshuar | Rruge/person | Konfigurime totale |
|---|---|---|---|---|---|
| 1 | 5 | 3 | 4 | 125 | 2.4 × 10⁸ |
| 2 | 7 | 4 | 5 | 217 | 4.8 × 10¹¹ |
| 3 | 7 | 5 | 5 | 707 | 1.8 × 10¹⁴ |
| 4 | 9 | 5 | 6 | 941 | 6.9 × 10¹⁷ |
| 5 | 9 | 5 | 6 | 941 | 6.9 × 10¹⁷ |

Progresioni rritet rende, ashtu si e pershkruan Progression Map. Karta 5 me buxhet 9 pyetjesh
pret qe lojtari ta zvogeloje nje hapesire prej 10¹⁷ konfigurimesh. Kjo ndodh sepse cdo pergjigje
e prere me AC-3 heq shume me teper se nje qelize.

### 2c. Hamendja e rastesishme — 1,000,000 prova per karte

Pasi e hoqem rregullin R09 (tani fitohet me person + dhome + ore te sakta, pa prova), matem sa
shpesh fiton nje lojtar qe qellon rastesisht:

| Karta | Kombinime | Teorike | E matur | Fitore ne 1M |
|---|---|---|---|---|
| 1 | 60 | 0.0167 | 0.0165 | 16,511 |
| 2 | 140 | 0.0071 | 0.0071 | 7,082 |
| 3 | 175 | 0.0057 | 0.0057 | 5,703 |
| 4 | 270 | 0.0037 | 0.0036 | 3,603 |
| 5 | 270 | 0.0037 | 0.0037 | 3,702 |

E matura perputhet me teoriken, pra loja nuk ka ndonje anshmeri te fshehur.

Konkluzioni praktik: **Karta 1 fitohet me hamendje nje here ne 60 prova**, dhe meqe nuk ka
limit provash, nje lojtar kembengules e kalon pa menduar fare. Kartat 4 dhe 5 jane nje ne 270.
Per te zbutur kete pa e kthyer R09, do te mjaftonte nje limit provash per rast, ose ulja e
yjeve kur akuza nuk eshte e provuar.

---

## Test 3 — PEN test

Loja eshte nje build WebGL krejtesisht client-side. Nuk ka backend, nuk ka login, nuk ka
API. Prandaj modeli i kercenimit eshte i vogel: lojtari mund te demtoje vetem lojen e vet.
Nuk ka te dhena te perdoruesve dhe nuk ka cfare te vidhet.

### Cfare u kontrollua

| Vektori | Rezultati |
|---|---|
| Te dhena sekrete ne build | Asnje. Pa API key, pa token, pa URL serveri ne `Assets/Alibi` |
| Trafik rrjeti nga loja | Asnje. Pa `System.Net`, pa `UnityWebRequest` |
| Shkrim/lexim skedaresh | Asnje. Pa `System.IO.File`, pa `persistentDataPath` |
| Input i perdoruesit | Vetem klikime dhe tasta. Pa fusha teksti, pa `eval`, pa injektim |
| Gjendja e progresit | **E manipulueshme** — shih me poshte |
| Zgjidhja e rastit | **E pranishme ne klient** — shih me poshte |

### Gjetja 1 — progresi manipulohet nga konsola (rendesi: e ulet)

`PlayerPrefs` ne WebGL eshte IndexedDB i zakonshem. Kushdo qe hap DevTools mund ta ndryshoje
`alibi_card_5_won` ne 1 dhe t'i hape te gjitha kartat pa luajtur asnje.

Me keq: `alibi_unlock_all` eshte nje debug switch qe **dergohet ne build-in publik**. Mjafton
ta besh 1 dhe `AlibiFlow.CardUnlocked` kthen `true` per cdo karte.

```csharp
// AlibiFlow.cs:121
public static bool CardUnlocked(int card)
{
    if (card <= 1 || UnlockAll) return true;
    return CardWon(card - 1);
}
```

Nuk ka asnje kontroll qe e verifikon progresin, sepse nuk ka ku te behet — gjithcka eshte ne
klient. **Nuk propozojme ta rregullojme.** Per nje loje single-player pa renditje globale,
lojtari qe e mashtron veten nuk demton askend. Vlen vetem te dihet se nese nje dite shtohet
leaderboard, asnje nga keto numra nuk mund te besohet pa server.

### Gjetja 2 — zgjidhja ndodhet brenda build-it (rendesi: e ulet, e pashmangshme)

`LevelCards.Card5()` i ka `Culprit`, `CrimeRoom` dhe `CrimeTime` te shkruara direkt ne kod.
Pas IL2CPP ato perfundojne ne WebAssembly, jo si tekst i lexueshem, por gjithsesi aty. Kush
di te lexoje `.wasm` i gjen.

Kjo nuk ka rregullim ne nje loje offline: zgjidhja duhet te jete diku qe loja ta verifikoje.
E vetmja menyre do te ishte verifikim ne server, qe nuk e kemi dhe nuk na duhet.

### Gjetja 3 — faqja publike ne Unity Play

Loja hapet mbi HTTPS nga `play.unity.com`, me certifikaten e Unity. Nuk kontrollojme ne
hosting-un, pra nuk ka cfare te konfigurohet nga ana jone. Build-i nuk ben asnje kerkese jashte,
pra nuk ka CORS, nuk ka mixed content dhe nuk ka cookies.

### Permbledhje

Asnje problem sigurie qe kerkon veprim. Gjetja e vetme per ta mbajtur shenim eshte
`alibi_unlock_all` ne build-in publik — nuk demton, por eshte debug code qe doli jashte.

---

## Gjetje anesore: GDD nuk perputhet me kodin

Gjate ndertimit te modelit per Test 2 dolen dy mosperputhje mes GDD v0.1 (seksioni 6) dhe
`LevelCards.cs`:

| Pika | GDD thote | Kodi ka |
|---|---|---|
| Lidhja e Bodrumit | Kuzhina–Bodrumi, dead end | `SH–BO` (Shkallet–Bodrumi) |
| Numri i dhomave | 10, me "Dhoma e gjumit" | 9, pa "Dhoma e gjumit" |

Testet u bene kunder **kodit**, sepse kodi eshte ai qe luhet. Por njeri nga te dy dokumentet
duhet perditesuar para dorezimit perfundimtar, perndryshe nje korrigjues qe lexon GDD-ne dhe
pastaj luan lojen i gjen te ndryshme.

Kjo prek edhe Karten 5: rruga e Blerimit eshte `SA → HO → SH → BO → SH`. Me grafin e GDD-se
(Bodrumi lidhet vetem me Kuzhinen) ajo rruge do te ishte e pavlefshme dhe karta e
pazgjidhshme. Me grafin e kodit eshte ne rregull.

## Si te riprodhohen

```
python3 tools/alibi_tests.py
```

Test 1 behet me dore sipas pese hapave me lart. Test 3 eshte analize kodi; per ta
riverifikuar:

```
grep -rn "PlayerPrefs\." AlibiUnity/Assets/Alibi
grep -rn "UnityWebRequest\|System.Net\|System.IO.File" AlibiUnity/Assets/Alibi
```
