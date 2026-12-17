"""
Tiling wear for the plain metals and paints, the cloth of the lampshades lit from inside,
and the face of 07's staff card.   python Tools/PropArt/make_surfaces.py
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Props", "surfaces"))
FONTS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "ThirdParty", "Fonts"))
N = 512
rng = np.random.default_rng(84)


def cloud(beta, stretch=(1, 1), n=N):
    """Noise that tiles, with power falling as 1 / f^beta. 0..1, median 0.5."""
    fy, fx = np.meshgrid(np.fft.fftfreq(n) * n * stretch[1], np.fft.fftfreq(n) * n * stretch[0], indexing="ij")
    f = np.hypot(fx, fy)
    f[0, 0] = 1
    spec = np.fft.fft2(rng.standard_normal((n, n))) / f ** (beta / 2)
    spec[0, 0] = 0
    v = np.real(np.fft.ifft2(spec))
    r = v.ravel().argsort().argsort().reshape(n, n) / (n * n - 1)
    return r


def step(v, lo, hi):
    t = np.clip((v - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def scratches(count, length, bright):
    big = Image.new("L", (N * 3, N * 3))
    d = ImageDraw.Draw(big)
    for _ in range(count):
        x, y = rng.uniform(0, N, 2)
        a, l = rng.normal(0.35, 0.7), rng.uniform(0.2, 1) * length
        v = int(rng.uniform(0.3, 1) * bright)
        for ox in (0, N, 2 * N):
            for oy in (0, N, 2 * N):
                d.line((x + ox, y + oy, x + ox + np.cos(a) * l, y + oy + np.sin(a) * l), fill=v)
    return np.asarray(big.crop((N, N, 2 * N, 2 * N)), np.float32) / 255


def normal(h, k):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k
    dy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * k
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def put(name, a):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name))


def grey(v):
    return np.dstack([v, v, v])


def metal():
    smear, spots, fine = cloud(3.2), cloud(2.6), cloud(1.2)
    tarnish = 0.45 * step(spots, 0.66, 0.98)
    s = scratches(260, 90, 200)
    base = 0.84 + 0.12 * smear - 0.34 * tarnish + 0.22 * s
    warm = np.dstack([np.ones((N, N)), 1 - 0.10 * tarnish, 1 - 0.22 * tarnish])
    put("worn_metal_base.png", grey(base) * warm)
    smooth = 0.78 - 0.30 * step(smear, 0.4, 0.9) - 0.42 * tarnish + 0.12 * (fine - 0.5) + 0.15 * s
    z = np.zeros((N, N))
    put("worn_metal_mask.png", np.dstack([0.95 - 0.55 * tarnish, 1 - 0.2 * tarnish, z, smooth]))
    put("worn_metal_normal.png", normal(0.6 * spots + 0.5 * fine - 0.8 * s, 0.8))


def paint():
    smear, spots, fine = cloud(3.4), cloud(2.3), cloud(1.4)
    chips = step(spots, 0.984, 0.990)
    halo = step(spots, 0.93, 0.985) * (1 - chips)
    film = step(smear, 0.5, 0.95)
    s = scratches(90, 60, 160)
    col = grey(0.98 - 0.05 * fine) * (1 - film[..., None] * np.array([0.10, 0.15, 0.26])) * (1 - halo[..., None] * np.array([0.15, 0.28, 0.42]))
    col = col * (1 - chips[..., None]) + chips[..., None] * np.array([0.20, 0.13, 0.09])
    put("worn_paint_base.png", col - 0.10 * s[..., None])
    put("worn_paint_mask.png", np.dstack([0.15 * chips, 1 - 0.3 * chips, np.zeros((N, N)), 0.88 - 0.32 * film - 0.6 * chips - 0.15 * s + 0.08 * (fine - 0.5)]))
    put("worn_paint_normal.png", normal(0.5 * cloud(2.0) - 2.2 * chips - 0.3 * s, 0.7))


def lampshade():
    """u runs round the shade, v from its bottom wire to its top one."""
    v = np.linspace(1, 0, N)[:, None] * np.ones((1, N))
    yy, xx = np.mgrid[0:N, 0:N]
    weave = 0.5 + 0.25 * np.sin(xx * np.pi * 2 / 4) * 0.5 + 0.25 * np.sin(yy * np.pi * 2 / 4) * 0.5 + 0.16 * (cloud(0.8, (1, 6)) - 0.5) + 0.16 * (cloud(0.8, (6, 1)) - 0.5)
    age = 0.7 * step(cloud(3.6), 0.4, 1.0)
    band = np.maximum(step(v, 0.955, 0.965), 1 - step(v, 0.040, 0.050))
    base = np.dstack([0.80 - 0.10 * age, 0.72 - 0.15 * age, 0.56 - 0.20 * age]) * (0.86 + 0.22 * weave)[..., None]
    base = base * (1 - 0.45 * band[..., None])
    put("shade_base.png", base)
    # The bulb hangs a little under the middle; cloth is brightest beside it and browner away from it.
    hot = np.exp(-((v - 0.40) / 0.34) ** 2)
    lit = 0.46 + 0.54 * hot
    glow = np.dstack([lit, lit ** 1.22, lit ** 1.7]) * (0.80 + 0.30 * weave - 0.22 * age)[..., None] * (1 - 0.82 * band[..., None])
    put("shade_glow.png", glow)


def font(size, name="SourceHanSerifCN-Regular.otf"):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def card():
    W, H = 1032, 660
    k = Image.new("RGB", (W, H), (206, 196, 168))
    d = ImageDraw.Draw(k)
    d.rectangle((0, 0, W, 148), fill=(112, 24, 20))
    d.text((W / 2, 74), "静养楼　员工证", font=font(74), fill=(226, 212, 178), anchor="mm")
    # The photograph: head and shoulders, long since scratched out.
    ph = Image.new("L", (250, 320), 150)
    p = ImageDraw.Draw(ph)
    p.ellipse((-30, 226, 280, 520), fill=52)
    p.polygon([(98, 226), (152, 226), (142, 272), (125, 292), (108, 272)], fill=196)
    p.rectangle((104, 196, 146, 244), fill=138)
    p.ellipse((72, 66, 178, 222), fill=164)
    p.pieslice((64, 46, 186, 190), 178, 362, fill=34)
    ph = ph.filter(ImageFilter.GaussianBlur(4.5))
    p = ImageDraw.Draw(ph)
    for _ in range(64):
        a = rng.normal(0.6, 0.5)
        x, y, l = rng.normal(125, 26), rng.normal(140, 34), rng.uniform(30, 92)
        p.line((x - np.cos(a) * l, y - np.sin(a) * l, x + np.cos(a) * l, y + np.sin(a) * l), fill=int(rng.uniform(205, 250)), width=int(rng.integers(1, 5)))
    sepia = Image.merge("RGB", [ph.point(lambda v: int(v * 0.96)), ph.point(lambda v: int(v * 0.87)), ph.point(lambda v: int(v * 0.72))])
    k.paste((226, 218, 196), (46, 186, 46 + 274, 186 + 344))
    k.paste(sepia, (58, 198))
    for i, (a, b) in enumerate((("姓名", ""), ("工号", "07"), ("部门", "客房　夜班"))):
        y = 238 + i * 106
        d.text((372, y), a, font=font(44), fill=(84, 66, 52), anchor="lm")
        d.line((500, y + 34, 960, y + 34), fill=(120, 98, 78), width=3)
        d.text((516, y - 4), b, font=font(88 if i == 1 else 52), fill=(112, 24, 20) if i == 1 else (46, 38, 34), anchor="lm")
    # The name has been rubbed away with something hard.
    for _ in range(70):
        x, y = rng.uniform(510, 900), 238 + rng.normal(-6, 12)
        q = rng.uniform(0.84, 1.1)
        d.line((x, y, x + rng.uniform(30, 120), y + rng.normal(0, 7)), fill=tuple(int(c * q) for c in (214, 204, 178)), width=int(rng.integers(2, 6)))
    d.text((W / 2, 604), "此证遗失不补", font=font(32), fill=(120, 98, 78), anchor="mm")
    a = np.asarray(k, np.float32) / 255
    dirt = np.asarray(Image.fromarray((cloud(2.6) * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy))
    worn = step(dirt, 0.55, 0.95) * 0.30 + (1 - step(edge, 0, 60)) * 0.35
    a = a * (1 - worn[..., None] * np.array([0.5, 0.65, 0.8]))
    put("staff_card.png", a)


def linen():
    """Poly Haven's rough_linen is dyed blue; this is its weave alone, for any colour of cloth."""
    src = os.path.join(FONTS, "..", "PolyHavenTextures", "rough_linen", "rough_linen_diff_1k.jpg")
    a = np.asarray(Image.open(src).convert("L")).astype(float) / 255
    a = np.clip(0.82 + (a - a.mean()) * 1.3, 0, 1)
    Image.fromarray((a * 255).astype(np.uint8)).convert("RGB").save(os.path.join(OUT, "linen_base.jpg"), quality=92)


def aged(k, W, H, strength=0.30, rim=0.35, tone=(0.5, 0.65, 0.8)):
    """Thumbs, pockets and years."""
    a = np.asarray(k, np.float32) / 255
    dirt = np.asarray(Image.fromarray((cloud(2.6) * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy))
    worn = step(dirt, 0.55, 0.95) * strength + (1 - step(edge, 0, 60)) * rim
    return a * (1 - worn[..., None] * np.array(tone))


def master():
    """The card that opens everything: front, with its stripe showing through along the foot."""
    W, H = 1032, 660
    k = Image.new("RGB", (W, H), (74, 18, 20))
    d = ImageDraw.Draw(k)
    d.rectangle((0, 0, W, 128), fill=(40, 10, 13))
    d.rectangle((0, 520, W, 618), fill=(16, 13, 13))
    d.text((56, 64), "静养楼　管家办公室", font=font(50), fill=(206, 178, 122), anchor="lm")
    d.text((56, 250), "总门禁", font=font(138), fill=(222, 196, 140), anchor="lm")
    d.text((62, 396), "MASTER", font=font(64, "SpecialElite-Regular.ttf"), fill=(190, 160, 108), anchor="lm")
    d.text((W - 60, 396), "01", font=font(118, "SpecialElite-Regular.ttf"), fill=(222, 196, 140), anchor="rm")
    d.line((56, 452, W - 60, 452), fill=(150, 118, 74), width=3)
    d.text((56, 486), "仅限封楼当日使用", font=font(34), fill=(178, 148, 100), anchor="lm")
    for _ in range(46):
        x, y, a, l = rng.uniform(0, W), rng.uniform(0, H), rng.normal(0.2, 0.5), rng.uniform(20, 190)
        d.line((x, y, x + np.cos(a) * l, y + np.sin(a) * l), fill=tuple(int(v) for v in rng.uniform(70, 130, 1).repeat(3)), width=1)
    put("master_card.png", aged(k, W, H, 0.25, 0.2))


def clock():
    n = 1024
    k = Image.new("RGB", (n, n), (214, 204, 178))
    d = ImageDraw.Draw(k)
    c = n / 2
    for i in range(60):
        a = i / 60 * 2 * np.pi
        big = i % 5 == 0
        r0, r1 = (404, 452) if big else (432, 452)
        d.line((c + np.sin(a) * r0, c - np.cos(a) * r0, c + np.sin(a) * r1, c - np.cos(a) * r1), fill=(38, 32, 28), width=13 if big else 5)
    for i in range(1, 13):
        a = i / 12 * 2 * np.pi
        d.text((c + np.sin(a) * 336, c - np.cos(a) * 336), str(i), font=font(96), fill=(38, 32, 28), anchor="mm")
    d.text((c, 372), "静养楼", font=font(44), fill=(112, 24, 20), anchor="mm")
    d.text((c, 682), "一九七九", font=font(27), fill=(96, 78, 62), anchor="mm")
    put("clock_face.png", aged(k, n, n, 0.35, 0.0))


NEWS_FRONT = [
    ("山区连日大雾　公路夜间慢行", "本报讯　入冬以来，本县北部山区连日大雾，能见度不足二十米。县公路段提醒过往车辆夜间减速慢行，行至谷口弯道须鸣笛。据气象站预报，大雾天气将持续至月底。公路段已在弯道处增设反光桩十二根，并安排专人值守。司机同志如遇路边行人招手，请勿停车，可向前方道班报告。"),
    ("供销社冬菜到货", "县供销社本周调入大白菜四万斤、萝卜一万八千斤，凭购货本供应，每户限购五十斤。城关、河东两门市部延长营业至晚七时。年货组织工作也已着手进行。"),
    ("邮电局增开长途电话", "为方便群众，县邮电局自本月二十日起，长途电话受理时间延长至晚九时。谷口方向线路因故中断，正在抢修，恢复时间另行通知。"),
    ("文化宫放映消息", "周六晚七时放映彩色故事片一部，票价一角五分。周日上午加映儿童专场。地点在县文化宫礼堂，请对号入座，场内禁止吸烟。"),
    ("拾物招领", "城关派出所近日收到蓝色工作服一件，左袖口撕去一角，口袋内有员工牌一枚，字迹不清。请失主携带有效证明前往认领。"),
]
NEWS_SCANDAL = [
    ("六天　八名员工　一张剂量单", "本报讯　本月十六日傍晚，一名临时工作人员从谷口静养楼步行七公里抵达道班，随身携带内部通知、剂量单各一件。县公安局于当晚封锁现场。剂量单显示，该楼以夜班提神茶为名，长期向留守员工投放药剂，员工被编为对照组，本人均不知情。"),
    ("封楼通知全文", "第六日十八时起，本楼全部出入口执行物理封闭。在册住客、临时员工不在撤离名单内，封楼前不得告知。落款为管家办公室。记者核对了两份文件上的印章，与该楼历年单据一致。"),
    ("管理层四人去向不明", "警方在楼内找到空置的疗程室与一部停在地下层的货梯。撤离名单所列管理层四人、医师二人均未到案。登记簿上全部住客的退房时间，写的是同一个钟点。"),
    ("家属可到县医院登记", "县医院已腾出病房两层。凡有亲属曾在谷口静养楼疗养或做工者，请携户口簿前往登记。值班电话全天有人接听。"),
    ("未能核实的房间", "搜查人员在客房层清点房门时，记下的房号比建筑图纸多出一间。"),
]


def wrap(d, text, f, width):
    out, line = [], ""
    for ch in text:
        if d.textlength(line + ch, font=f) > width and ch not in "，。、；：”）":
            out.append(line)
            line = ""
        line += ch
    return out + [line]


def newspaper(name, stories, lead_size, advert):
    """The front page of the county paper, folded in half: the upper half is all that shows."""
    W, H = 1500, 1080
    ink, soft = (34, 31, 30), (64, 58, 54)
    k = Image.new("RGB", (W, H), (196, 186, 160))
    d = ImageDraw.Draw(k)
    d.text((60, 92), "雾谷日报", font=font(118), fill=(132, 26, 22), anchor="lm")
    d.text((W - 60, 62), "一九八四年十二月二十三日　星期日", font=font(26), fill=soft, anchor="rm")
    d.text((W - 60, 104), "农历甲子年十一月初二　今日四版", font=font(26), fill=soft, anchor="rm")
    d.line((50, 172, W - 50, 172), fill=ink, width=5)
    d.line((50, 181, W - 50, 181), fill=ink, width=2)
    body, head = font(23), font(34)
    y0 = 206
    d.text((60, y0 + lead_size * 0.55), stories[0][0], font=font(lead_size), fill=ink, anchor="lm")
    y = y0 + int(lead_size * 1.3)
    cols, gap = 4, 34
    cw = (W - 120 - gap * (cols - 1)) / cols
    tops = [y] * cols
    # The photograph runs over two columns under the headline.
    px, pw, ph = 60, int(cw * 2 + gap), 300
    rr = Image.new("L", (pw, ph), 120)
    p = ImageDraw.Draw(rr)
    for i in range(ph):
        p.line((0, i, pw, i), fill=int(176 - 70 * i / ph))
    if advert:
        # A road going up into nothing.
        p.polygon([(pw * 0.30, ph), (pw * 0.74, ph), (pw * 0.525, ph * 0.38), (pw * 0.500, ph * 0.38)], fill=92)
        for i, x in enumerate((0.16, 0.24, 0.80, 0.88, 0.70)):
            top = ph * (0.10 + 0.07 * i % 0.3)
            p.line((pw * x, ph * 0.86, pw * x, top), fill=70 + i * 10, width=7 - i)
            for b in range(5):
                q = top + b * 26
                p.line((pw * x, q + 22, pw * x + (34 - b * 3) * (1 if b % 2 else -1), q), fill=76 + i * 10, width=3)
    else:
        # The house from the road, its windows dark but one.
        p.rectangle((pw * 0.14, ph * 0.30, pw * 0.86, ph * 0.86), fill=66)
        p.polygon([(pw * 0.11, ph * 0.31), (pw * 0.89, ph * 0.31), (pw * 0.80, ph * 0.17), (pw * 0.20, ph * 0.17)], fill=48)
        for j in range(2):
            for i in range(8):
                x, yq = pw * (0.185 + i * 0.083), ph * (0.40 + j * 0.23)
                p.rectangle((x, yq, x + 24, yq + 40), fill=206 if (i, j) == (1, 1) else 34)
        p.rectangle((pw * 0.47, ph * 0.66, pw * 0.53, ph * 0.86), fill=24)
    rr = rr.filter(ImageFilter.GaussianBlur(5))
    # Printed in dots.
    v = np.asarray(rr, np.float32) / 255
    yy, xx = np.mgrid[0:ph, 0:pw]
    u, w_ = (xx + yy) * np.pi / 5.0, (xx - yy) * np.pi / 5.0
    dots = (0.5 + 0.25 * (np.cos(u) + np.cos(w_))) < v * 1.02
    img = np.where(dots[..., None], np.array([196, 186, 160]), np.array([40, 37, 36])).astype(np.uint8)
    k.paste(Image.fromarray(img).filter(ImageFilter.GaussianBlur(0.7)), (px, y))
    d.rectangle((px, y, px + pw, y + ph), outline=ink, width=2)
    tops[0] = tops[1] = y + ph + 14

    def lay(col, title, text, limit):
        x, yy_ = 60 + col * (cw + gap), tops[col]
        if title:
            for line in wrap(d, title, head, cw):
                d.text((x, yy_), line, font=head, fill=ink)
                yy_ += 44
            yy_ += 4
        for line in wrap(d, text, body, cw):
            if yy_ > limit:
                return line
            d.text((x, yy_), line, font=body, fill=soft)
            yy_ += 33
        tops[col] = yy_ + 26
        d.line((x, yy_ + 10, x + cw, yy_ + 10), fill=(120, 110, 96), width=1)
    ad = (60 + 2 * (cw + gap), 648, W - 60, H - 40)
    lay(0, "", stories[0][1], H - 60)
    lay(1, stories[4][0], stories[4][1], H - 60)
    lay(2, stories[1][0], stories[1][1], (ad[1] if advert else H) - 60)
    lay(3, stories[2][0], stories[2][1], (ad[1] if advert else H) - 60)
    if not advert:
        lay(2, stories[3][0], stories[3][1], H - 60)
    for c in range(1, cols):
        x = 60 + c * (cw + gap) - gap / 2
        a, b = (y + ph + 14 if c == 1 else y), H - 40
        if advert and c == 3:
            b = ad[1] - 12
        d.line((x, a, x, b), fill=(140, 130, 112), width=1)
    if advert:
        d.rectangle(ad, outline=ink, width=5)
        d.rectangle((ad[0] + 9, ad[1] + 9, ad[2] - 9, ad[3] - 9), outline=ink, width=1)
        mid = (ad[0] + ad[2]) / 2
        d.text((mid, ad[1] + 62), "诚　聘", font=font(62), fill=(132, 26, 22), anchor="mm")
        d.text((mid, ad[1] + 138), "夜班临时工　一名", font=font(46), fill=ink, anchor="mm")
        for i, line in enumerate(("包食宿。工作清闲，空气养人。", "有无经验均可，性格安静者优先。", "谷口静养楼　管家办公室　面洽")):
            d.text((mid, ad[1] + 206 + i * 48), line, font=font(31), fill=ink, anchor="mm")
        d.text((mid, ad[1] + 350 - 2), "（长期有效）", font=font(24), fill=soft, anchor="mm")
    a = aged(k, W, H, 0.22, 0.25, (0.35, 0.5, 0.7))
    # Creased down the middle, and soft where the fold has been handled.
    xx = np.abs(np.arange(W) - W / 2)
    a = a * (1 - 0.18 * np.exp(-(xx / 5.0) ** 2) - 0.05 * np.exp(-(xx / 60.0) ** 2))[None, :, None]
    put(name, a)


def weave(n, threads, depth=0.30):
    """Plain weave seen from above: threads over and under, none of them quite the same."""
    y, x = np.mgrid[0:n, 0:n] / n
    u, v = x * threads, y * threads
    over = (np.floor(u) + np.floor(v)) % 2
    warp, weft = np.abs(np.sin(np.pi * u)), np.abs(np.sin(np.pi * v))
    h = np.where(over > 0.5, warp * (0.6 + 0.4 * weft), weft * (0.6 + 0.4 * warp))
    return 1 - depth + depth * h


def bandage():
    """Gauze: one turn of the roll from bottom to top, its upper edge in the shadow of the next."""
    g = weave(N, 46, 0.34) * (0.88 + 0.16 * cloud(1.6))
    v = np.linspace(1, 0, N)[:, None]
    g = g * (1 - 0.46 * np.exp(-v / 0.045)) * (1 - 0.12 * np.exp(-(1 - v) / 0.10))
    old = step(cloud(2.6), 0.80, 0.97)[..., None]
    rgb = g[..., None] * np.array([0.93, 0.90, 0.84])
    rgb = rgb * (1 - old * np.array([0.22, 0.40, 0.46]))
    put("bandage.png", rgb)


def scrap():
    """A corner torn off a dark blue work coat: frayed all round, threads standing out of it."""
    n = N
    y, x = np.mgrid[0:n, 0:n] / n - 0.5
    a = np.arctan2(y, x)
    r = np.hypot(x * 1.04, y * 1.12)
    edge = 0.395 + 0.035 * np.sin(a * 3 + 0.6) + 0.028 * np.sin(a * 5 + 2.0) + 0.02 * (cloud(1.2) - 0.5) * 2
    body = r < edge
    im = Image.fromarray((body * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    for _ in range(120):
        t = rng.uniform(-np.pi, np.pi)
        e = 0.385 + 0.035 * np.sin(t * 3 + 0.6) + 0.028 * np.sin(t * 5 + 2.0)
        l = rng.uniform(0.02, 0.085)
        # Threads run with the cloth, not with the tear.
        way = np.round(t / (np.pi / 2)) * (np.pi / 2) + rng.normal(0, 0.16)
        x0, y0 = (0.5 + np.cos(t) * e / 1.04) * n, (0.5 + np.sin(t) * e / 1.12) * n
        d.line((x0, y0, x0 + np.cos(way) * l * n, y0 + np.sin(way) * l * n), fill=255, width=2)
    alpha = np.asarray(im, np.float32) / 255
    g = weave(n, 54, 0.5) * (0.78 + 0.4 * cloud(1.8))
    worn = step(r / edge, 0.82, 1.0)[..., None]
    rgb = g[..., None] * np.array([0.085, 0.125, 0.23]) * (1 + worn * 0.7)
    put("scrap.png", np.dstack([rgb, alpha]))


def register():
    """Two pages of the guests' register, ink only: room, name, came, left. The last column is filled in already."""
    hand = "LongCang-Regular.ttf"
    left = [("001", "许", "三月初九"), ("002", "林", "五月十七"), ("003", "方", "五月廿二"), ("005", "周", "六月初四"), ("006", "郑", "七月初一"), ("008", "", ""),
            ("101", "何", "七月十三"), ("102", "吴", "八月初二"), ("103", "沈", "八月初二"), ("105", "马", "八月廿九"), ("106", "邵", "九月初七")]
    right = [("108", "孟", "九月十一"), ("员工", "01", "九月二十"), ("员工", "02", "九月二十"), ("员工", "03", "十月初五"), ("员工", "04", "十月初五"), ("员工", "05", "十月十九"),
             ("员工", "06", "十月十九"), ("员工", "07", "第一日"), ("员工", "08", "第四日")]
    W, H = 820, 1400
    for name, rows in (("register_left.png", left), ("register_right.png", right)):
        im = Image.new("RGBA", (W, H), (40, 34, 30, 0))
        d = ImageDraw.Draw(im)
        rule = (120, 60, 50, 150)
        for x in (30, 190, 345, 560, 790):
            d.line((x, 60, x, 1340), fill=rule, width=3)
        for i in range(14):
            y = 60 + i * 98.5
            d.line((30, y, 790, y), fill=rule, width=3)
        for x, t in ((110, "房号"), (267, "姓名"), (452, "入住"), (675, "退房")):
            d.text((x, 110), t, font=font(44), fill=(120, 40, 34, 230), anchor="mm")
        for i, (room, who, came) in enumerate(rows):
            y = 60 + (i + 1.5) * 98.5
            fresh = who == "08"
            ink = (14, 16, 34, 255) if fresh else (34, 38, 62, int(rng.uniform(190, 235)))
            for x, t, size in ((110, room, 62), (267, who, 72), (452, came, 54), (675, "" if not who else "第六日 18:00", 46)):
                d.text((x + rng.normal(0, 4), y + rng.normal(0, 4)), t, font=font(size, hand), fill=ink, anchor="mm", stroke_width=2, stroke_fill=ink)
        im.save(os.path.join(OUT, name))


def papers():
    newspaper("news_fog.png", NEWS_FRONT, 72, True)
    newspaper("news_scandal.png", [("静养楼“对照组”名单曝光", NEWS_SCANDAL[0][1])] + NEWS_SCANDAL[1:], 88, False)


for f in (metal, paint, lampshade, card, linen, master, clock, papers, bandage, scrap, register):
    f()
