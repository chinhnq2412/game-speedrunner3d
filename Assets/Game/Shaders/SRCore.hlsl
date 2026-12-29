#ifndef SPEEDRUNNER_CORE_INCLUDED
#define SPEEDRUNNER_CORE_INCLUDED

// The look of Speed Runner, without anything of Unity: no globals, no textures, no "out" parameters, only functions of their
// arguments. The shaders fetch textures and light and call these functions; a preview outside Unity can compile the same text.

// Only the way that a pixel takes is worked out. Without this mark a compiler may work out all of them and pick one.
#ifndef SR_BRANCH
#define SR_BRANCH [branch]
#endif

// ---------------------------------------------------------------- colour and light

// sRGB to linear. Vertex colours and palette bytes are stored as they look on a screen.
half3 SRToLinear(half3 c)
{
    return c * (c * (c * half(0.305306011) + half(0.682171111)) + half(0.012522878));
}

// A window of the districts that Overdrive lights. Its alpha carries the step in which its block lights up, close to the two values that
// windows have without it: n for one that glows already, 255 - n for dark glass, n from 1 to 20: 16 steps of the first district and one for
// each of the other four (DistrictLight.cs). Every other colour comes back as it is: the models use alphas from 25 to 228 for what glows a
// little. city: amber as stored in a colour, and the number of steps that are lit; at 0 the picture is the one without steps.
half4 SRCityWindow(half4 colour, float4 city)
{
    float code = floor(float(colour.a) * 255.0 + 0.5);
    float glows = step(0.5, code) * step(code, 20.5);
    float dark = step(234.5, code) * step(code, 254.5);
    float lit = (glows + dark) * saturate(city.w - (glows * code + dark * (255.0 - code)) + 1.0);
    half own = half(lerp(lerp(float(colour.a), 0.0, glows), 1.0, dark));
    return half4(lerp(colour.rgb, half3(city.xyz), half(lit)), own * half(1.0 - lit));
}

// Rough way back, only used to mix two paints as a painter sees them.
half3 SRToScreen(half3 c)
{
    return sqrt(max(c, half3(0.0, 0.0, 0.0)));
}

// Mixes two linear colours evenly to the eye. Several mixes one after the other are made between the roots and squared once at the end:
// that is the same colour, and a root costs a phone as much as many products.
half3 SRMix(half3 a, half3 b, half share)
{
    half3 m = lerp(SRToScreen(a), SRToScreen(b), share);
    return m * m;
}

struct SRLight
{
    float3 direction;   // towards the sun
    half3 sun;          // linear colour x strength
    half shadow;        // 1 lit, 0 shaded
    half3 up;           // light without the sun on faces that look up, sideways and down
    half3 side;
    half3 down;
};

// The three ambient colours meet at the horizon without an edge.
half3 SRAmbient(SRLight light, float3 normal)
{
    half y = half(normal.y);
    half3 above = lerp(light.side, light.up, y * y);
    half3 below = lerp(light.side, light.down, y * y);
    return y > half(0.0) ? above : below;
}

// What a shadow of the sun takes from the light of the sky as well: something stands close above the ground there, and the snow
// around it throws back mostly blue. Without it a runner would hardly touch the ground.
half3 SRVeil(half shadow)
{
    return lerp(half3(0.60, 0.64, 0.87), half3(1.0, 1.0, 1.0), shadow);
}

// Light on a matt face. On a face that looks straight up it is 1.0 in the sun, so a key keeps the colour of the palette.
half3 SRDiffuse(SRLight light, float3 normal)
{
    half toSun = half(saturate(dot(normal, light.direction)));
    return SRAmbient(light, normal) * SRVeil(light.shadow) + light.sun * (toSun * light.shadow);
}

// Light on ground that is partly snow: 0 is the matt face above, 1 is snow. Snow lets light through: the shaded side of a lump stays soft.
half3 SRGroundLight(SRLight light, float3 normal, half snow)
{
    half toSun = half(dot(normal, light.direction));
    half soft = saturate(toSun * half(0.8) + half(0.2) * saturate(half(1.0) - abs(toSun - half(0.6))));
    soft = max(soft, saturate(toSun * half(0.5) + half(0.5)) * half(0.40));
    half3 around = SRAmbient(light, normal) * SRVeil(light.shadow) * lerp(half3(1.0, 1.0, 1.0), half3(1.02, 0.985, 1.07), snow);
    return around + light.sun * (lerp(saturate(toSun), soft, snow) * light.shadow);
}

// A soft highlight; gloss is 0 to 1.
half SRGlint(SRLight light, float3 normal, float3 toCamera, half power)
{
    float3 middle = normalize(light.direction + toCamera);
    return half(pow(saturate(dot(normal, middle)), power)) * light.shadow;
}

// The highlight of a key: a small bright one, power 38, with a wide soft one of power 9 around it. Products instead of two powers.
half SRKeyGlint(SRLight light, float3 normal, float3 middle)
{
    float x = saturate(dot(normal, middle));
    float x2 = x * x;
    float x4 = x2 * x2;
    float x8 = x4 * x4;
    float x32 = x8 * x8 * x8 * x8;
    return half(x32 * x4 * x2 + x8 * x * 0.25) * light.shadow;
}

// A highlight of power 90, drawn out along a rim: seen along the rim it hardly ends, across it stays thin.
half SRRimGlint(SRLight light, float3 normal, float3 middle)
{
    float3 along = normalize(cross(float3(0.0, 1.0, 0.0), normal) + float3(0.0001, 0.0, 0.0));
    float x = saturate(dot(normal, normalize(middle - along * (dot(middle, along) * 0.90))));
    float x2 = x * x;
    float x8 = x2 * x2 * x2 * x2;
    float x16 = x8 * x8;
    float x64 = x16 * x16 * x16 * x16;
    return half(x64 * x16 * x8 * x2) * light.shadow;
}

// ---------------------------------------------------------------- keys

struct SRKeyPaint
{
    half3 amber;
    half3 coral;
    half3 aqua;
    half3 cream;
    half3 ink;
    half3 lit;          // yellow of a letter on a pressed key
    half3 snow;
    half3 track;
    half clear;         // 1 with the setting "Clear dangers"
};

struct SRKeyState
{
    half amber;
    half coral;
    half path;
    half rim;
    half glyph;         // cell, -1 none
    half inkKind;       // 0 cream letter, 1 white, 2 aqua, 3 ink, 4 amber
    half strength;
    half extra;         // Bank key: progress of the dwell. Other keys: how freshly the seam was cleared by a step
    half falls;         // how near the fall of the key is on a road that falls away, 1 while it falls
};

struct SRKeyPoint
{
    half3 colour;       // linear vertex colour
    half part;          // 0 skirt, 1 shoulder, 2 top, 3 dish centre, 4 seam snow, 5 tray of light under a key that can fall
    half edge;          // metres to the outline of the cap
    half pixel;         // metres that one pixel covers at the edge
    half4 grain;        // snow noise: value, slope along x, slope along z, finer value
    half legend;        // distance value of the legend atlas
    half legendPixel;   // change of that value across one pixel
    half outline;       // how far below 0.5 the outline of a picture ends
    half letter;        // brightness of a letter at the present speed, 0.65 to 0.85
    half shown;         // share of a letter that is left at this distance
    half picture;       // the same for a picture
    half2 tint;         // share of the colour of a faded picture that its key takes: aqua and amber signs, white ones
    half distant;       // 0 near, 1 where a row is only a few pixels high
    half3 strip;        // linear colour of the road as a whole, for the flat seams of the middle detail
    float2 middle;      // metres from the middle of the key, right and along the road, for the dwell ring of the Bank key
    half band;          // inner end of the ink band of the Bank key, metres from the outline; 0 on other keys
};

struct SRSurface
{
    half3 albedo;
    half3 glow;
    half own;           // share of light that the paint gives itself: a lit key keeps its colour in the shade too
    half gloss;
    half rimGloss;      // highlight that runs along the rim
    half snow;
    half2 bump;
};

half SRInside(half value, half border, half pixel)
{
    return saturate((value - border) / max(pixel, half(0.0005)) + half(0.5));
}

half3 SRInk(SRKeyPaint paint, half kind)
{
    half3 c = paint.cream;
    c = kind > half(0.5) ? half3(1.0, 1.0, 1.0) : c;
    c = kind > half(1.5) ? paint.aqua : c;
    c = kind > half(2.5) ? paint.ink : c;
    c = kind > half(3.5) ? paint.amber : c;
    return c;
}

// Snow that lies on a key. The patches on the rim and those on the top are one thing: they start at the outline of the cap,
// thin out inwards and end before the letter. x: cover, y: how thick the snow is here, 0 at the outline of a patch.
half2 SRKeySnow(half4 grain, half edge, half spare)
{
    half noise = grain.x * half(0.86) + grain.w * half(0.14);
    half border = half(0.55) + half(1.15) * saturate(edge) + spare;
    half over = noise - border;
    return half2(smoothstep(half(0.0), half(0.07), over), saturate(over * half(5.0)));
}

// Lays the snow of a key on a surface. Its outline falls away on all sides, so the light gives it a lit and a blue side.
SRSurface SRUnderSnow(SRSurface s, SRKeyPaint paint, half4 grain, half2 snow)
{
    half thin = snow.x * (half(1.0) - snow.y);
    s.albedo = lerp(s.albedo, SRMix(paint.snow, paint.track, thin * half(0.30)), snow.x * half(0.97));
    s.snow = snow.x;
    s.bump = grain.yz * (snow.x * (half(0.30) + half(1.25) * thin));
    s.own *= half(1.0) - snow.x;
    s.gloss *= half(1.0) - snow.x;
    s.rimGloss *= half(1.0) - snow.x;
    return s;
}

// Everything that lies on the flat top: state colour, thin snow, legend.
SRSurface SRKeyTop(SRKeyPaint paint, SRKeyState key, SRKeyPoint p)
{
    SRSurface s;
    half threatened = step(half(0.004), key.coral);
    // A key cools from its rim to its middle: the amber draws back and turns a little to gold, and what it leaves has the colour of the
    // key again at once. Mixed evenly over the key, amber would become mud on blue and green, and a light tint between looks like ice.
    half warm = key.amber * (half(1.0) - threatened);
    half front = lerp(half(1.05), half(-0.1), warm);
    half lit = saturate((p.edge - front) / max(p.pixel, half(0.09))) * step(half(0.004), warm);
    half3 amber = SRToScreen(paint.amber);
    half3 gold = lerp(SRToScreen(paint.lit), amber, half(0.45));
    half3 tone = lerp(SRToScreen(p.colour), lerp(gold, amber, saturate(warm * half(2.0) - half(0.6))), lit);
    tone = lerp(tone, SRToScreen(paint.coral), key.coral);
    half3 top = tone * tone;

    // Few keys are in danger, fall or bank.
    SR_BRANCH
    if (key.coral + key.falls + key.extra * p.band > half(0.0))
    {
        // Ink edge of a threat, 0.08 m wide inside the shoulder, twice as wide with clear dangers.
        half frame = SRInside(half(0.225) + half(0.08) * paint.clear, p.edge, p.pixel) * key.coral;
        top = lerp(top, paint.ink, frame);
        half verge = SRInside(half(0.24) + half(0.08) * paint.clear, p.edge, p.pixel) * key.falls;
        top = lerp(top, paint.coral, verge);

        // The ring of the Bank key fills clockwise while the runner stands on it.
        half turn = half(frac(atan2(p.middle.x, p.middle.y) * 0.15915494 + 1.0));
        half ring = step(turn, key.extra) * SRInside(p.band * half(0.8), p.edge, p.pixel) * SRInside(p.edge, half(0.14) + p.band * half(0.1), p.pixel);
        top = lerp(top, paint.cream, ring * step(half(0.01), p.band));
        tone = SRToScreen(top);
    }

    // Legend: letters are mixed into the top, pictures cover it. A letter gets darker with speed but stays cream: mixed with the
    // paint of its key it would turn grey, khaki or pink.
    half given = key.strength * step(half(-0.5), key.glyph);
    half written = half(0.0);
    s.albedo = top;
    SR_BRANCH
    if (given > half(0.0))
    {
        half letterKind = half(1.0) - step(half(0.5), key.inkKind);
        half3 weights = half3(0.213, 0.715, 0.072);
        half bright = saturate(p.letter + warm * half(0.35) + key.path * half(0.3));
        half dimmed = lerp(dot(top, weights) / dot(paint.cream, weights), half(1.0), bright);
        half3 sign = SRInk(paint, key.inkKind);
        // On the typed path a letter is lit yellow and nothing else, and so is a white arrow of the runway. Without a path nothing changes here.
        half arrow = step(half(0.5), key.inkKind) * (half(1.0) - step(half(1.5), key.inkKind));
        half3 ink = lerp(sign, lerp(paint.lit, paint.cream, half(0.4) * (half(1.0) - key.path)), letterKind * saturate(warm + key.path));
        ink = lerp(ink, paint.lit, arrow * key.path);
        ink *= lerp(half(1.0), dimmed, letterKind);
        half strength = given * lerp(p.picture, p.shown, letterKind);
        half outlined = step(half(1.5), key.inkKind) * (half(1.0) - step(half(2.5), key.inkKind)) + step(half(3.5), key.inkKind);
        // From afar the whole key stands for its picture: aqua where a jump lands, plain amber where it starts, plain coral in a danger.
        half white = (half(1.0) - letterKind) * (half(1.0) - step(half(1.5), key.inkKind));
        half tint = given * (half(1.0) - p.picture) * (half(1.0) - threatened) * (outlined * p.tint.x + white * p.tint.y);
        tone = lerp(tone, SRToScreen(sign), tint);
        half border = SRInside(p.legend, half(0.5) - p.outline, p.legendPixel) * outlined;
        half fill = SRInside(p.legend, half(0.5), p.legendPixel);
        s.albedo = lerp(lerp(tone * tone, paint.cream, border * strength), ink, fill * strength);
        written = max(fill, border) * strength;
    }

    s.own = max(lit * half(0.8), key.coral * half(0.6));
    s.gloss = half(0.03);
    s.rimGloss = half(0.0);

    // A step shakes the snow off, and a cleared key stays clean for as long as its track lasts.
    half2 snow = SRKeySnow(p.grain, p.edge, written * half(0.30));
    snow.x *= (half(1.0) - warm) * (half(1.0) - key.coral) * (half(1.0) - saturate(key.extra * half(1.5))) * step(p.band, half(0.01));
    s = SRUnderSnow(s, paint, p.grain, snow);

    half flash = key.coral * key.amber;
    s.albedo = lerp(s.albedo, half3(1.0, 1.0, 1.0), flash * half(0.35));
    s.glow = s.albedo * (s.own * half(0.05));
    return s;
}

// The light rim. The same snow lies on it, and the outline against the seam is broken by it.
SRSurface SRKeyShoulder(SRKeyPaint paint, SRKeyState key, SRKeyPoint p)
{
    SRSurface s;
    half threatened = step(half(0.004), key.coral);
    half warm = key.amber * (half(1.0) - threatened);
    // Far away the rows are only a few pixels high: rim and top come closer there, or they would flicker.
    half3 rim = SRToScreen(p.colour * lerp(half3(0.80, 0.86, 0.96), half3(0.52, 0.56, 0.66), p.distant));
    // The light of a step leaves the rim first, together with the amber beside it.
    rim = lerp(rim, SRToScreen(paint.cream), saturate(warm * half(4.0) - half(3.0)) * half(0.40));
    rim = lerp(rim, SRToScreen(paint.amber), key.rim * half(0.9));
    rim = lerp(rim, SRToScreen(paint.lit), key.path * half(0.85));
    // On a road that falls away coral runs round the rim before the key goes.
    rim = lerp(rim, SRToScreen(paint.coral), max(key.coral * half(0.75), key.falls));
    s.albedo = rim * rim;
    s.own = max(max(key.rim, key.falls * half(0.9)), max(key.path * half(0.6), warm * half(0.12)));
    s.gloss = half(0.12);
    s.rimGloss = half(0.85) * (half(1.0) - p.distant);
    half2 snow = SRKeySnow(p.grain, p.edge, saturate(key.extra) * half(0.20) + warm * half(0.12));
    s = SRUnderSnow(s, paint, p.grain, snow);
    s.glow = s.albedo * (s.own * half(0.15));
    return s;
}

// Height of a point of the seam snow in the space of its chunk. near: 1 at the cap, 0 in the middle of the seam. Where a foot has
// just pressed the key the snow beside it lies in a trench; the crest between the keys stays.
float SRSeamHeight(float height, float near, float cleared)
{
    return lerp(height, min(height, -0.115), cleared * near);
}

// Snow in the seam. Where a foot has just pressed the key it lies lower and is darker: the runner's track.
SRSurface SRKeySeam(SRKeyPaint paint, SRKeyState key, SRKeyPoint p)
{
    SRSurface s;
    half near = saturate(p.edge * half(0.392));
    half cleared = saturate(key.extra) * saturate(near * half(1.9) + half(0.12));
    // Hollows between the grains, and a thin line of shade where the snow meets the cap.
    half hollow = saturate(half(0.62) - p.grain.x) * half(0.34) + saturate(half(0.45) - p.grain.w) * half(0.16);
    half contact = smoothstep(half(0.80), half(1.0), near) * half(0.42);
    half3 tone = lerp(SRToScreen(p.colour), SRToScreen(paint.track), saturate(max(cleared * half(0.62), max(hollow, contact))));
    tone = lerp(tone, SRToScreen(p.strip), p.distant * half(0.9));
    s.albedo = tone * tone;
    s.glow = half3(0.0, 0.0, 0.0);
    s.own = half(0.0);
    s.gloss = half(0.0);
    s.rimGloss = half(0.0);
    s.snow = half(1.0);
    s.bump = p.grain.yz * half(0.95);
    return s;
}

// The tray is light itself: it shows its own colour. Its underside, with alpha 0, is no light and keeps its colour while the key falls.
SRSurface SRKeySkirt(SRKeyPaint paint, SRKeyState key, SRKeyPoint p)
{
    SRSurface s;
    half tray = step(half(4.5), p.part);
    half shines = tray * saturate(p.edge);
    s.albedo = lerp(p.colour, paint.coral, shines * key.falls * half(0.75));
    s.glow = half3(0.0, 0.0, 0.0);
    s.own = shines;
    s.gloss = half(0.1) * (half(1.0) - tray);
    s.rimGloss = half(0.0);
    s.snow = half(0.0);
    s.bump = half2(0.0, 0.0);
    return s;
}

// One way out: with several returns the compiler warns of a value that was never set.
SRSurface SRKeySurface(SRKeyPaint paint, SRKeyState key, SRKeyPoint p)
{
    SRSurface s = SRKeySkirt(paint, key, p);
    SR_BRANCH
    if (p.part > half(3.5) && p.part < half(4.5))
    {
        s = SRKeySeam(paint, key, p);
    }
    else SR_BRANCH if (p.part > half(1.5) && p.part < half(3.5))
    {
        s = SRKeyTop(paint, key, p);
    }
    else SR_BRANCH if (p.part > half(0.5) && p.part < half(1.5))
    {
        s = SRKeyShoulder(paint, key, p);
    }

    return s;
}

// Light on a surface made above.
half3 SRKeyLight(SRSurface s, SRLight light, float3 normal, float3 toCamera)
{
    // Snow on a rim lies flatter than the rim itself.
    float3 n = normalize(lerp(normal, float3(0.0, 1.0, 0.0), float(s.snow) * 0.6) + float3(s.bump.x, 0.0, s.bump.y));
    half3 lit = s.albedo * lerp(SRGroundLight(light, n, s.snow), half3(1.0, 1.0, 1.0), s.own) + s.glow;

    // Snow has no gloss, and most of the floor is snow or lies under it.
    SR_BRANCH
    if (s.gloss > half(0.001))
    {
        float3 middle = normalize(light.direction + toCamera);
        half shine = SRKeyGlint(light, n, middle) * s.gloss;
        half grazing = half(1.0) - half(saturate(dot(n, toCamera)));
        lit += light.up * (grazing * grazing * grazing * half(0.35) * s.gloss);

        // Only the rims, which have a gloss of their own as well.
        SR_BRANCH
        if (s.rimGloss > half(0.001))
        {
            shine += SRRimGlint(light, n, middle) * s.rimGloss;
        }

        lit += light.sun * shine;
    }

    return lit;
}

// ---------------------------------------------------------------- open snow and decks

// colour: linear vertex colour, snow: 1 on snow and 0 on painted deck, grain and wide: the snow noise at this place, read finely
// and coarsely, near: 1 close to the camera and 0 where the grain would only flicker, loose: 1 on snow that a foot has just thrown
// up, which is all lumps.
half3 SRSnowGround(half3 colour, half snow, half4 grain, half4 wide, half near, half loose, SRLight light, float3 normal)
{
    half2 slope = (grain.yz * (half(0.30) * near + half(0.45) * loose) + wide.yz * (half(0.16) + half(0.90) * loose)) * snow;
    float3 n = normalize(normal + float3(slope.x, 0.0, slope.y));
    half hollow = (half(1.0) - wide.x) * half(0.03) + (half(1.0) - grain.x) * half(0.035) * near;
    half3 albedo = colour * (half(1.0) - hollow * snow);
    half crease = saturate(half(0.55) - wide.x) * loose;
    albedo *= half3(1.0, 1.0, 1.0) - half3(0.46, 0.45, 0.22) * crease;
    return albedo * SRGroundLight(light, n, snow);
}

// ---------------------------------------------------------------- puffs

struct SRPuff
{
    half cover;
    half deep;          // 1 on the balls, less in the creases between them
    float3 normal;
};

float SRRandom(float2 at)
{
    return frac(sin(dot(at, float2(12.9898, 78.233))) * 43758.547);
}

// One round mass of a lump; several melt into one uneven hill. xy: slope x weight, z: height x weight, w: weight. The sum of some
// of them, divided by its weight, is a smooth shape with its normal. flat: above 1 the mass is wider than high.
float4 SRMass(float2 p, float2 middle, float radius, float flat)
{
    float2 away = (p - middle) * float2(1.0, flat);
    float square = 1.0 / (radius * radius);
    float high = 1.0 - dot(away, away) * square;
    float weight = exp(clamp(high, -3.0, 1.0) * 5.0);
    return float4(away * float2(1.0, flat) * (2.0 * square), high, 1.0) * weight;
}

// Small broken pieces on a grid of cells: x cover, yz direction of the lit side. size: largest half width in cells.
float3 SRCrumbs(float2 grid, float seed, float share, float size)
{
    float2 cell = floor(grid);
    float chance = SRRandom(cell + seed * 61.0);
    float turn = SRRandom(cell + seed * 37.0 + 3.1) * 6.2831853;
    float2 middle = float2(SRRandom(cell + seed * 23.0 + 7.7), frac(chance * 17.0)) * 0.5 - 0.25;
    float2 away = frac(grid) - 0.5 - middle;
    float2 along = float2(cos(turn), sin(turn));
    float2 box = abs(float2(dot(away, along), dot(away, float2(-along.y, along.x))));
    float width = size * (0.35 + 0.65 * frac(chance * 7.0)) * step(1.0 - share, chance);
    float border = width - max(box.x + box.y * 0.35, box.y * 1.15);
    return float3(border, away / max(width, 0.02));
}

// Loose snow on a flat card: one big torn mass with one or two smaller ones that grow out of it, never the same outline twice,
// and a spray of crumbs around it. at: -1 to 1 across the card, grain and fine: two reads of the snow noise, age: 0 to 1.
// Only in the last part of its life a puff opens into thin haze.
SRPuff SRPuffShape(float2 at, half4 grain, half4 fine, half age, float seed)
{
    float a = frac(seed * 91.7);
    float b = frac(seed * 47.3);
    float c = frac(seed * 13.9);
    float turn = a * 6.2831853;
    float2 side = float2(cos(turn), sin(turn));
    float2 p = at + float2(grain.yz) * 0.20 + float2(fine.yz) * 0.10;
    float4 mass = SRMass(p, side * 0.10, 0.52 + 0.10 * b, 1.0 + 0.45 * c);
    mass += SRMass(p, side * -0.34 + float2(side.y, -side.x) * (b - 0.5) * 0.5, 0.30 + 0.14 * c, 1.0);
    mass += SRMass(p, side * 0.42 + float2(-side.y, side.x) * (c - 0.4) * 0.7, 0.20 + 0.16 * a, 1.25);
    float2 slope = mass.xy / mass.w;
    float high = mass.z / mass.w;

    float old = saturate(float(age) * 2.4 - 1.4);
    float torn = (float(grain.x) - 0.5) * 0.42 + (float(fine.x) - 0.5) * lerp(0.42, 0.85, old);
    float inside = high + torn;
    float lump = smoothstep(0.0, lerp(0.16, 0.85, old), inside);
    float3 crumbs = SRCrumbs((at * 0.5 + 0.5) * 7.0 + seed * 5.0, seed, 0.34, 0.30);
    float reach = 1.0 - smoothstep(0.62, 0.98, length(at));
    float crumb = saturate(crumbs.x * 9.0) * reach * (1.0 - old);

    SRPuff puff;
    bool isLump = lump > crumb;
    puff.cover = half(max(lump, crumb));
    puff.deep = half(saturate(isLump ? 0.40 + inside * 0.85 + torn * 0.6 : 1.0));
    puff.normal = isLump ? float3(slope * 0.42 + float2(grain.yz) * 1.15 + float2(fine.yz) * 0.95, 0.62) : float3(crumbs.yz, 0.7);
    puff.normal = normalize(puff.normal);
    return puff;
}

// A piece of crust that has broken off, in the middle of its card, with flat faces and sharp corners, and the crumbs that fly with
// it; they spread with age.
SRPuff SRCrumbShape(float2 at, half4 grain, half4 fine, half age, float seed)
{
    float2 lump = at * 1.9 + float2(fine.yz) * 0.16;
    float inside = 9.0;
    float3 face = float3(0.0, 0.0, 1.0);
    for (int i = 0; i < 6; i++)
    {
        float turn = (float(i) + 0.75 * SRRandom(float2(i, seed * 19.0))) * 1.0471976;
        float2 away = float2(cos(turn), sin(turn));
        float border = 0.50 + 0.42 * SRRandom(float2(seed * 31.0, i)) - dot(lump, away);
        if (border < inside)
        {
            inside = border;
            face = float3(away, 0.8);
        }
    }

    // The front of the piece is one more flat face, a little askew.
    float2 askew = float2(frac(seed * 57.0), frac(seed * 83.0)) - 0.5;
    face = inside > 0.24 + 0.10 * askew.x ? float3(askew * 0.9, 1.0) : face;
    float2 place = at / (0.40 + 0.60 * float(age));
    float3 crumbs = SRCrumbs((place * 0.5 + 0.5) * 7.0, seed, 0.42, 0.34);
    float crumb = saturate(crumbs.x * 10.0) * step(max(abs(place.x), abs(place.y)), 1.0);

    SRPuff puff;
    bool isLump = inside > 0.0;
    puff.cover = half(isLump ? saturate(inside * 14.0) : crumb);
    puff.deep = half(1.0);
    puff.normal = isLump ? normalize(face) + float3(float2(fine.yz) * 0.35, 0.0) : float3(crumbs.yz, 0.7);
    puff.normal = normalize(puff.normal);
    return puff;
}

// Powder drawn out behind a fast heel: fine threads that spread and thin out, a little haze between them and crumbs that fly along.
// at: across from -1 to 1, along from 0 at the heel to 1; threads: the snow noise read far along the streak and close across it.
SRPuff SRStreakShape(float2 at, half4 threads, half4 fine, half age, float seed)
{
    float across = abs(at.x) / (0.34 + 0.66 * at.y);
    float side = saturate(1.0 - across * across);
    float drawn = smoothstep(0.50, 0.68, float(threads.x)) * 0.60 + smoothstep(0.55, 0.70, float(fine.x)) * 0.70;
    float ends = smoothstep(0.0, 0.06, at.y) * saturate((1.0 - at.y) * 2.6);
    float haze = 0.22 * float(threads.x);
    float3 crumbs = SRCrumbs(float2(at.x * 4.5, at.y * 15.0) + seed * 9.0, seed, 0.40, 0.30);
    float crumb = saturate(crumbs.x * 8.0) * smoothstep(0.02, 0.2, at.y) * step(across, 1.0) * saturate((1.0 - at.y) * 4.0);

    SRPuff puff;
    puff.cover = half(max(saturate(drawn + haze) * ends * side, crumb) * (1.0 - 0.45 * float(age)));
    puff.deep = half(1.0);
    puff.normal = normalize(float3(0.0, 0.6, 0.8));
    return puff;
}

// Light in a puff: much of it passes through, so the dark side is the bluish shade colour and never grey.
half3 SRPuffLight(SRLight light, float3 normal, half3 shade)
{
    half toSun = half(dot(normal, light.direction)) * half(0.5) + half(0.5);
    half above = half(normal.y) * half(0.5) + half(0.5);
    half bright = saturate(toSun * half(0.95) + above * half(0.95) - half(0.46));
    half3 full = light.up + light.sun * half(0.72);
    return lerp(full * shade * half(0.86), full, bright);
}

// ---------------------------------------------------------------- the shade below a runner

// Cover of the soft shade on the ground right below a body. at: -1 to 1 across its card; pressed: 1 when a foot is on the ground,
// 0 in the middle of a stride, when the shade is wide and pale.
half SRContactShadow(float2 at, half pressed)
{
    float r = length(at);
    float wide = saturate(1.0 - r);
    float tight = saturate(1.0 - r * 2.1);
    return half(wide * wide * 0.52 + tight * tight * 0.62 * float(pressed));
}

// ---------------------------------------------------------------- marks on the floor

struct SRMarkPaint
{
    half3 body;
    half3 edge;
    half3 tooth;
    half fill;          // cover of the inside
    half progress;      // 0 to 1: a second, denser fill grows from the middle; full when the danger lands
    half clear;         // 1 with the setting "Clear dangers": broader lines, larger teeth and chevrons, a denser fill with an ink edge
};

// In full precision: with halfs the HLSL compiler stops with an internal error (X8000) at the comparisons of these two functions.
float SRCovers(float value, float border, float pixel)
{
    return saturate((value - border) / max(pixel, 0.0005) + 0.5);
}

// Coral ring with an ink line on both sides and white teeth that point inwards. at: metres from the middle.
float4 SRMarkRing(SRMarkPaint paint, float2 at, float radius, float width, float teeth, float pixel)
{
    float r = length(at);
    float inner = radius - width;
    float cover = SRCovers(radius, r, pixel);
    float body = SRCovers(r, inner, pixel) * cover;
    float grown = SRCovers(inner * float(paint.progress), r, pixel);
    float bold = float(paint.clear);
    float fill = float(paint.fill);
    // Not much denser than without the setting: the white zigzags of the keys below have to be seen.
    float alpha = cover * (body + (1.0 - body) * lerp(fill * (1.0 + 0.5 * bold), saturate(fill * (2.4 + 0.3 * bold)), grown));
    float3 colour = float3(paint.body);
    float turn = frac(atan2(at.x, at.y) * 0.15915494 * teeth) - 0.5;
    float depth = saturate((r - inner) / width);
    float toothPixel = pixel * teeth * 0.15915494 / max(r, 0.1);
    float tooth = SRCovers(depth * (0.30 + 0.12 * bold), abs(turn), toothPixel) * step(0.16, depth) * step(depth, 0.80) * body;
    colour = lerp(colour, float3(paint.tooth), tooth);
    // Of the thin ring that still follows the runner some coral has to be left.
    float lineWidth = 0.055 + bold * min(0.055, width * 0.18);
    float ink = max(SRCovers(r, radius - lineWidth, pixel), SRCovers(r, inner - lineWidth, pixel) * SRCovers(inner, r, pixel)) * cover;
    // The time that is left can be read from a line that comes outwards, without telling two reds apart.
    float front = inner * float(paint.progress);
    ink = max(ink, bold * step(0.2, front) * SRCovers(lineWidth * 0.6, abs(r - front), pixel) * (1.0 - body));
    colour = lerp(colour, float3(paint.edge), ink);
    return float4(colour, max(alpha, ink));
}

// Coral band across a lane with an ink line around it and white chevrons that point to the runner (towards -y).
// at: metres from the middle, halfSize: half width and half length.
float4 SRMarkBand(SRMarkPaint paint, float2 at, float2 halfSize, float pitch, float flow, float pixel)
{
    float2 inside = halfSize - abs(at);
    float border = min(inside.x, inside.y);
    float cover = SRCovers(border, 0.0, pixel);
    float bold = float(paint.clear);
    float body = 1.0 - SRCovers(border, 0.28 + 0.08 * bold, pixel);
    float4 c = float4(float3(paint.body), cover * max(body, float(paint.fill) * (1.0 + 0.5 * bold)));
    float wave = (frac((at.y - abs(at.x) * 0.55) / pitch + flow) - 0.5) * pitch;
    float chevron = SRCovers(0.17 + 0.09 * bold, abs(wave), pixel) * SRCovers(halfSize.x * (0.55 + 0.13 * bold) - abs(at.x), 0.0, pixel) * (1.0 - body);
    c = lerp(c, float4(float3(paint.tooth), cover), chevron * (0.85 + 0.15 * bold));
    float ink = 1.0 - SRCovers(border, 0.06 + 0.06 * bold, pixel);
    c.rgb = lerp(c.rgb, float3(paint.edge), ink);
    return c;
}

#endif
