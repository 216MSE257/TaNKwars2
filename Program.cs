using Raylib_cs;
using System.Numerics;

namespace TankWarsInfinite
{
    enum ObjType { WALL, GOLD, HOSTAGE, EXIT, MINE, BOSS, ENEMY, KAMIKAZE, SNIPER, HEALER, BARREL }

    class Bullet {
        public Vector2 Pos, Vel;
        public bool Active = true, IsEnemy = false;
        public Bullet(Vector2 pos, Vector2 vel, bool enemy = false) { Pos = pos; Vel = vel; IsEnemy = enemy; }
    }

    class GameObject {
        public Rectangle Rect;
        public ObjType Type;
        public bool IsActive = true;
        public string Message = "";
        public float Health = 100f, ShootTimer = 0f;
        public GameObject(float x, float y, float w, float h, ObjType t, int level, string msg = "") {
            Rect = new Rectangle(x, y, w, h); Type = t; Message = msg;
            // --- ZORLUK ÖLÇEKLERME ---
            float scale = 1.0f + (level * 0.15f); // Her seviye %15 daha güçlü düşmanlar
            if (t == ObjType.BOSS) Health = 500f * scale;
            else if (t == ObjType.SNIPER) Health = 40f * scale;
            else if (t == ObjType.HEALER) Health = 50f * scale;
            else if (t == ObjType.KAMIKAZE) Health = 30f * scale;
            else Health = 60f * scale;
        }
    }

    class Program {
        static int ScreenWidth = 1200, ScreenHeight = 900;
        static Vector2 playerPos = new Vector2(100, 100);
        static float bodyAngle = 0, turretAngle = 0, playerHP = 100f, playerMaxHP = 100f;
        static float playerSpeed = 4.2f, playerDamage = 35f, fireRate = 0.4f, lastFireTime = 0f;
        static int money = 0, level = 1, highScore = 1;
        static bool isStoreOpen = false, shouldNextLevel = false;

        static List<GameObject> worldObjects = new List<GameObject>();
        static List<Bullet> bullets = new List<Bullet>();
        static RenderTexture2D fogOfWar;
        static string currentDialogue = "SONSUZ SAVAS BASLADI!";
        static float dialogueTimer = 3.0f;

        static void Main() {
            Raylib.InitWindow(ScreenWidth, ScreenHeight, "TANK WARS: INFINITE WARFARE");
            Raylib.SetTargetFPS(60);
            fogOfWar = Raylib.LoadRenderTexture(ScreenWidth, ScreenHeight);
            GenerateLevel();

            while (!Raylib.WindowShouldClose()) {
                if (shouldNextLevel) { 
                    level++; 
                    if (level > highScore) highScore = level;
                    GenerateLevel(); 
                    shouldNextLevel = false; 
                    currentDialogue = $"SEVIYE {level} - DIKKATLI OL!";
                    dialogueTimer = 3f;
                }
                
                if (Raylib.IsKeyPressed(KeyboardKey.M)) isStoreOpen = !isStoreOpen;

                if (!isStoreOpen) Update(); else UpdateStore();
                Draw();
            }
            Raylib.UnloadRenderTexture(fogOfWar);
            Raylib.CloseWindow();
        }

        static void GenerateLevel() {
            worldObjects.Clear(); bullets.Clear();
            playerPos = new Vector2(80, 80);
            playerHP = playerMaxHP; // Her seviye başı canı tazele
            
            // Sınır Duvarları
            worldObjects.Add(new GameObject(0, 0, ScreenWidth, 25, ObjType.WALL, level));
            worldObjects.Add(new GameObject(0, ScreenHeight-25, ScreenWidth, 25, ObjType.WALL, level));
            worldObjects.Add(new GameObject(0, 0, 25, ScreenHeight, ObjType.WALL, level));
            worldObjects.Add(new GameObject(ScreenWidth-25, 0, 25, ScreenHeight, ObjType.WALL, level));

            // Rastgele Harita Oluşturma (Seviye arttıkça karmaşıklık artar)
            SpawnSafe(Math.Min(10, 5 + level/2), 110, 110, ObjType.WALL);
            SpawnSafe(2 + level/2, 45, 45, ObjType.ENEMY);
            SpawnSafe(1 + level/3, 35, 35, ObjType.KAMIKAZE);
            SpawnSafe(1 + level/4, 30, 30, ObjType.SNIPER);
            if (level >= 2) SpawnSafe(1 + level/5, 35, 35, ObjType.HEALER);
            if (level % 5 == 0) SpawnSafe(1, 120, 120, ObjType.BOSS); // Her 5 seviyede bir Boss

            SpawnSafe(4 + level/2, 25, 25, ObjType.BARREL);
            SpawnSafe(3, 25, 25, ObjType.GOLD);
            
            worldObjects.Add(new GameObject(ScreenWidth-110, ScreenHeight-110, 70, 70, ObjType.EXIT, level));
        }

        static void SpawnSafe(int count, int w, int h, ObjType type) {
            for (int i = 0; i < count; i++) {
                int att = 0;
                while (att < 100) {
                    float rx = Raylib.GetRandomValue(150, 1050), ry = Raylib.GetRandomValue(150, 750);
                    Rectangle r = new Rectangle(rx, ry, w, h);
                    bool col = worldObjects.Any(o => Raylib.CheckCollisionRecs(r, o.Rect)) || Vector2.Distance(new Vector2(rx, ry), playerPos) < 250;
                    if (!col) { worldObjects.Add(new GameObject(rx, ry, w, h, type, level)); break; }
                    att++;
                }
            }
        }

        static void Update() {
            float dt = Raylib.GetFrameTime();
            Vector2 nextPos = playerPos;

            if (Raylib.IsKeyDown(KeyboardKey.W)) nextPos += MoveVec(bodyAngle, playerSpeed);
            if (Raylib.IsKeyDown(KeyboardKey.S)) nextPos -= MoveVec(bodyAngle, playerSpeed * 0.6f);
            if (Raylib.IsKeyDown(KeyboardKey.A)) bodyAngle -= 3.5f;
            if (Raylib.IsKeyDown(KeyboardKey.D)) bodyAngle += 3.5f;

            if (!CheckWallCol(new Vector2(nextPos.X, playerPos.Y))) playerPos.X = nextPos.X;
            if (!CheckWallCol(new Vector2(playerPos.X, nextPos.Y))) playerPos.Y = nextPos.Y;

            turretAngle = (float)(Math.Atan2(Raylib.GetMouseY() - playerPos.Y, Raylib.GetMouseX() - playerPos.X) * 180 / Math.PI);
            
            if (Raylib.IsMouseButtonDown(0) && Raylib.GetTime() - lastFireTime > fireRate) {
                bullets.Add(new Bullet(playerPos, MoveVec(turretAngle, 15.0f))); lastFireTime = (float)Raylib.GetTime();
            }

            // Düşman Yapay Zekası
            foreach (var o in worldObjects.Where(o => o.IsActive)) {
                Vector2 c = new Vector2(o.Rect.X + o.Rect.Width/2, o.Rect.Y + o.Rect.Height/2);
                float dist = Vector2.Distance(playerPos, c);

                if (o.Type == ObjType.KAMIKAZE && dist < 500) {
                    Vector2 dir = Vector2.Normalize(playerPos - c);
                    o.Rect.X += dir.X * (3.5f + level * 0.1f); 
                    o.Rect.Y += dir.Y * (3.5f + level * 0.1f);
                    if (dist < 45) { playerHP -= (40 + level); o.IsActive = false; }
                }
                else if (o.Type == ObjType.ENEMY && dist < 450) AIShoot(o, c, dt, 1.4f, 8f);
                else if (o.Type == ObjType.SNIPER && dist < 800) AIShoot(o, c, dt, 3.0f, 20f);
                else if (o.Type == ObjType.HEALER && dist < 600) {
                    foreach (var h in worldObjects.Where(x => x.IsActive && x.Type >= ObjType.BOSS)) h.Health += (0.1f + level * 0.02f);
                }
            }

            // Mermiler
            for (int i = bullets.Count - 1; i >= 0; i--) {
                bullets[i].Pos += bullets[i].Vel;
                bool rem = false;
                foreach (var o in worldObjects.Where(o => o.IsActive)) {
                    if (Raylib.CheckCollisionPointRec(bullets[i].Pos, o.Rect)) {
                        if (o.Type == ObjType.BARREL) { Detonate(o); rem = true; break; }
                        if (!bullets[i].IsEnemy && o.Type >= ObjType.BOSS) { o.Health -= playerDamage; rem = true; break; }
                        if (o.Type == ObjType.WALL) { rem = true; break; }
                    }
                }
                if (!rem && bullets[i].IsEnemy && Raylib.CheckCollisionPointCircle(bullets[i].Pos, playerPos, 22)) { playerHP -= (10 + level); rem = true; }
                if (rem || bullets[i].Pos.X < 0 || bullets[i].Pos.X > ScreenWidth || bullets[i].Pos.Y < 0 || bullets[i].Pos.Y > ScreenHeight) bullets.RemoveAt(i);
            }

            HandleInteractions();
            if (dialogueTimer > 0) dialogueTimer -= dt;
            if (playerHP <= 0) { 
                currentDialogue = $"OYUN BITTI! SKORUN: {level}";
                dialogueTimer = 5f;
                playerHP = 100; level = 1; money = 0; playerDamage = 35; GenerateLevel(); 
            }
        }

        static void Detonate(GameObject barrel) {
            barrel.IsActive = false;
            Vector2 bC = new Vector2(barrel.Rect.X + 12, barrel.Rect.Y + 12);
            foreach (var o in worldObjects.Where(o => o.IsActive && o.Type != ObjType.WALL)) {
                if (Vector2.Distance(bC, new Vector2(o.Rect.X, o.Rect.Y)) < 170) o.Health -= (150 + level * 10);
            }
            if (Vector2.Distance(bC, playerPos) < 170) playerHP -= 35;
        }

        static void AIShoot(GameObject o, Vector2 c, float dt, float r, float s) {
            o.ShootTimer += dt;
            if (o.ShootTimer > r) { bullets.Add(new Bullet(c, Vector2.Normalize(playerPos - c) * s, true)); o.ShootTimer = 0; }
        }

        static void HandleInteractions() {
            foreach (var o in worldObjects.Where(o => o.IsActive)) {
                if (o.Health <= 0 && o.Type != ObjType.WALL) { o.IsActive = false; money += (40 + level * 5); }
                if (Raylib.CheckCollisionRecs(new Rectangle(playerPos.X-20, playerPos.Y-20, 40, 40), o.Rect)) {
                    if (o.Type == ObjType.GOLD) { o.IsActive = false; money += 75; }
                    if (o.Type == ObjType.EXIT && !worldObjects.Any(x => x.IsActive && x.Type >= ObjType.BOSS && x.Type != ObjType.BARREL)) shouldNextLevel = true;
                }
            }
        }

        static void UpdateStore() {
            if (Raylib.IsKeyPressed(KeyboardKey.One) && money >= 120) { playerDamage += 15; money -= 120; }
            if (Raylib.IsKeyPressed(KeyboardKey.Two) && money >= 100) { playerSpeed += 0.4f; money -= 100; }
            if (Raylib.IsKeyPressed(KeyboardKey.Three) && money >= 150) { playerMaxHP += 25; playerHP = playerMaxHP; money -= 150; }
            if (Raylib.IsKeyPressed(KeyboardKey.Four) && money >= 200) { fireRate *= 0.85f; money -= 200; }
        }

        static void Draw() {
            Raylib.BeginTextureMode(fogOfWar);
            Raylib.ClearBackground(new Color(10, 10, 20, 230));
            Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
            Raylib.DrawCircleGradient((int)playerPos.X, (int)playerPos.Y, 380, Color.Blank, Color.Black);
            Raylib.EndBlendMode();
            Raylib.EndTextureMode();

            Raylib.BeginDrawing();
            Raylib.ClearBackground(new Color(25, 25, 25, 255));

            foreach (var o in worldObjects.Where(o => o.IsActive)) {
                Color c = o.Type switch {
                    ObjType.WALL => Color.DarkGray, ObjType.KAMIKAZE => Color.Orange,
                    ObjType.SNIPER => Color.SkyBlue, ObjType.HEALER => Color.Lime,
                    ObjType.BARREL => Color.Red, ObjType.BOSS => Color.Purple,
                    ObjType.EXIT => Color.Gold, _ => Color.Gray
                };
                if (o.Type == ObjType.BARREL) Raylib.DrawCircle((int)o.Rect.X+12, (int)o.Rect.Y+12, 15, c);
                else Raylib.DrawRectangleRec(o.Rect, c);
            }

            foreach (var b in bullets) Raylib.DrawCircleV(b.Pos, 4, b.IsEnemy ? Color.Red : Color.Yellow);

            // Tank Çizimi
            Raylib.DrawRectanglePro(new Rectangle(playerPos.X, playerPos.Y, 50, 40), new Vector2(25, 20), bodyAngle, Color.Green);
            Raylib.DrawRectanglePro(new Rectangle(playerPos.X, playerPos.Y, 35, 10), new Vector2(0, 5), turretAngle, Color.DarkGreen);
            Raylib.DrawCircleV(playerPos, 12, Color.Green);

            Raylib.DrawTextureRec(fogOfWar.Texture, new Rectangle(0, 0, ScreenWidth, -ScreenHeight), Vector2.Zero, Color.White);

            // UI
            Raylib.DrawRectangle(0, 0, ScreenWidth, 60, new Color(0, 0, 0, 200));
            Raylib.DrawText($"SEVIYE: {level}  MAX: {highScore}  HP: {(int)playerHP}  PARA: {money}", 25, 20, 22, Color.White);

            if (isStoreOpen) {
                Raylib.DrawRectangle(ScreenWidth/2-220, 250, 440, 380, new Color(0, 0, 0, 240));
                Raylib.DrawRectangleLines(ScreenWidth/2-220, 250, 440, 380, Color.Lime);
                Raylib.DrawText("--- GELISTIRME MARKRETI ---", ScreenWidth/2-160, 280, 22, Color.Gold);
                Raylib.DrawText($"[1] Hasar +15 (120 Altin)", ScreenWidth/2-180, 340, 20, Color.White);
                Raylib.DrawText($"[2] Hiz +0.4 (100 Altin)", ScreenWidth/2-180, 390, 20, Color.White);
                Raylib.DrawText($"[3] Max HP +25 (150 Altin)", ScreenWidth/2-180, 440, 20, Color.White);
                Raylib.DrawText($"[4] Atis Hizi (200 Altin)", ScreenWidth/2-180, 490, 20, Color.White);
                Raylib.DrawText("Devam etmek icin 'M' bas", ScreenWidth/2-120, 570, 16, Color.Gray);
            }

            if (dialogueTimer > 0) {
                Raylib.DrawRectangle(ScreenWidth/2 - 200, 820, 400, 40, new Color(0, 0, 0, 150));
                Raylib.DrawText(currentDialogue, ScreenWidth/2 - (currentDialogue.Length * 6), 830, 24, Color.Lime);
            }
            
            Raylib.EndDrawing();
        }

        static bool CheckWallCol(Vector2 p) => worldObjects.Any(o => o.IsActive && o.Type == ObjType.WALL && Raylib.CheckCollisionRecs(new Rectangle(p.X-22, p.Y-20, 44, 40), o.Rect));
        static Vector2 MoveVec(float a, float s) => new Vector2((float)Math.Cos(a * Math.PI/180) * s, (float)Math.Sin(a * Math.PI/180) * s);
    }
}