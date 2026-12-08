import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS_DIR = os.path.join(ROOT, "assets")
STORE_DIR = os.path.join(ROOT, "store-assets")
MSIX_ASSETS = os.path.join(ROOT, "store", "msix", "Assets")
DOCS_DIR = os.path.join(ROOT, "docs")

for d in (ASSETS_DIR, STORE_DIR, MSIX_ASSETS, DOCS_DIR):
    os.makedirs(d, exist_ok=True)

def draw_autosub_icon(size):
    ss = size * 2
    img = Image.new("RGBA", (ss, ss), (14, 20, 27, 255))
    draw = ImageDraw.Draw(img)

    pad = int(ss * 0.08)
    rad = int(ss * 0.20)
    draw.rounded_rectangle(
        (pad, pad, ss - pad, ss - pad),
        radius=rad,
        fill=(18, 28, 42, 255),
        outline=(0, 229, 255, 255),
        width=max(2, int(ss * 0.032))
    )

    # Subtle glow behind cinema frame
    glow = Image.new("RGBA", (ss, ss), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((int(ss * 0.2), int(ss * 0.16), int(ss * 0.8), int(ss * 0.72)), fill=(0, 229, 255, 90))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=max(2, ss * 0.05)))
    img = Image.alpha_composite(img, glow)
    draw = ImageDraw.Draw(img)

    # Play triangle upper-center
    cx = ss // 2
    cy = int(ss * 0.39)
    r = int(ss * 0.17)
    tri = [
        (cx - int(r * 0.72), cy - r),
        (cx + int(r * 1.02), cy),
        (cx - int(r * 0.72), cy + r),
    ]
    draw.polygon(tri, fill=(0, 229, 255, 255))

    # Clean subtitle pill bars bottom-center (emerald + crisp white lines)
    bar_w = int(ss * 0.54)
    bar_h = max(3, int(ss * 0.075))
    y1 = int(ss * 0.65)
    y2 = int(ss * 0.77)
    draw.rounded_rectangle((cx - bar_w // 2, y1, cx + bar_w // 2, y1 + bar_h), radius=bar_h // 2, fill=(16, 185, 129, 255))
    short_w = int(ss * 0.36)
    draw.rounded_rectangle((cx - short_w // 2, y2, cx + short_w // 2, y2 + bar_h), radius=bar_h // 2, fill=(232, 240, 250, 240))

    return img.resize((size, size), Image.LANCZOS)

def draw_wide_tile(w, h):
    img = Image.new("RGBA", (w, h), (14, 20, 27, 255))
    ic = draw_autosub_icon(int(h * 0.72))
    img.paste(ic, ((w - ic.width) // 2, (h - ic.height) // 2), ic)
    return img

def render_heroes():
    w, h = 1920, 1080
    img = Image.new("RGBA", (w, h), (12, 18, 26, 255))
    draw = ImageDraw.Draw(img)
    for y in range(0, h, 8):
        t = y / float(h)
        col = (int(12 + 10 * (1 - t)), int(18 + 18 * (1 - t)), int(28 + 26 * (1 - t)), 255)
        draw.rectangle((0, y, w, y + 8), fill=col)

    # Stylized video card frame + floating subtitle lines (text-free 1920x1080 PNG for Store super-hero slot)
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((w // 2 - 420, h // 2 - 280, w // 2 + 420, h // 2 + 280), fill=(0, 229, 255, 65))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=40))
    img = Image.alpha_composite(img, glow)
    draw = ImageDraw.Draw(img)

    # Dark cinema frame
    fx1, fy1, fx2, fy2 = 360, 180, 1560, 860
    draw.rounded_rectangle((fx1, fy1, fx2, fy2), radius=28, fill=(18, 27, 40, 255), outline=(0, 229, 255, 220), width=4)
    # Play icon
    cx, cy = w // 2, 460
    draw.polygon([(cx - 65, cy - 82), (cx + 95, cy), (cx - 65, cy + 82)], fill=(0, 229, 255, 255))
    # Subtitle bars
    draw.rounded_rectangle((cx - 320, 635, cx + 320, 675), radius=20, fill=(16, 185, 129, 255))
    draw.rounded_rectangle((cx - 210, 705, cx + 210, 742), radius=18, fill=(232, 240, 250, 240))

    img.convert("RGB").save(os.path.join(STORE_DIR, "hero-super-1920x1080.png"), format="PNG")

    promo = img.copy()
    pd = ImageDraw.Draw(promo)
    fp = next((p for p in [r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf"] if os.path.exists(p)), None)
    if fp:
        f_t = ImageFont.truetype(fp, 92)
        f_s = ImageFont.truetype(fp, 32)
        ttl = "AUTOSUB BY GRAFIGROW"
        tb = pd.textbbox((0, 0), ttl, font=f_t)
        pd.text(((w - (tb[2] - tb[0])) / 2, 46), ttl, font=f_t, fill=(255, 255, 255, 255))
        sub = "ZERO-CLUTTER HIDDEN .SRT & LOSSLESS MKV/MP4 EMBEDDER"
        sb = pd.textbbox((0, 0), sub, font=f_s)
        pd.text(((w - (sb[2] - sb[0])) / 2, 920), sub, font=f_s, fill=(0, 229, 255, 255))
    promo.convert("RGB").save(os.path.join(STORE_DIR, "hero-promo-16x9.jpg"), format="JPEG", quality=93)

    soc = promo.resize((1280, 720), Image.LANCZOS).crop((0, 40, 1280, 680))
    soc.convert("RGB").save(os.path.join(DOCS_DIR, "social-banner.png"), format="PNG")
    soc.convert("RGB").save(os.path.join(STORE_DIR, "banner-1280x640.png"), format="PNG")

def main():
    ic512 = draw_autosub_icon(512)
    ic512.save(os.path.join(ASSETS_DIR, "icon-512.png"))
    ic512.save(os.path.join(STORE_DIR, "icon-512.png"))
    ic512.save(os.path.join(ASSETS_DIR, "app.ico"), format="ICO", sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
    ic512.save(os.path.join(DOCS_DIR, "favicon.ico"), format="ICO", sizes=[(16,16),(32,32),(48,48)])

    msix_map = {
        300: ("icon-300.png", None),
        50: ("logo-50.png", "StoreLogo.png"),
        44: ("tile-44.png", "Square44x44Logo.png"),
        71: ("tile-71.png", "Square71x71Logo.png"),
        150: ("tile-150.png", "Square150x150Logo.png"),
        310: ("tile-310.png", "Square310x310Logo.png"),
    }
    for sz, (fn, mfn) in msix_map.items():
        im = draw_autosub_icon(sz)
        im.save(os.path.join(STORE_DIR, fn))
        if mfn: im.save(os.path.join(MSIX_ASSETS, mfn))

    wide = draw_wide_tile(310, 150)
    wide.save(os.path.join(STORE_DIR, "tile-wide-310x150.png"))
    wide.save(os.path.join(MSIX_ASSETS, "Wide310x150Logo.png"))
    splash = draw_wide_tile(620, 300)
    splash.save(os.path.join(STORE_DIR, "splash-620x300.png"))
    splash.save(os.path.join(MSIX_ASSETS, "SplashScreen.png"))
    render_heroes()
    print("Generated all AutoSub v2 icons, tiles, and banners.")

if __name__ == "__main__":
    main()
