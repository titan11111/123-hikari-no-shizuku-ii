# Days/day123 で実行: python3 apply_boss3d.py
import shutil, os
R='Project/Assets/Scripts/Runtime/'
os.makedirs('Backup_phase36', exist_ok=True)
shutil.copy(R+'StageView.cs','Backup_phase36/StageView.cs')
shutil.copy('boss3d/BossLook.cs', R+'BossLook.cs')
shutil.copy('boss3d/SlimeLitSprite.shader', 'Project/Assets/Resources/SlimeLitSprite.shader')
s=open(R+'StageView.cs').read()
def sub(a,b):
    global s
    assert a in s, a
    s=s.replace(a,b,1)
# 絵の原点を足元の軸(ax, 下端)にして、横の縮めで振り向けるようにする
sub('sprites[i] = Sprite.Create(sheet.texture, rect, new Vector2(0, 1), 1, 0, SpriteMeshType.FullRect);',
    'sprites[i] = Sprite.Create(sheet.texture, rect, new Vector2((float)f.ax / f.w, 0), 1, 0, SpriteMeshType.FullRect);')
sub('''            renderer.sortingOrder = 8;
            updates.Add(() =>
            {
                var b = world.Boss;''','''            renderer.sortingOrder = 8;
            var look = new BossLook(world, renderer, stageInfo.text, transform);
            updates.Add(() =>
            {
                var b = world.Boss;''')
sub('''                if (b == null) return;
                int pose''','''                if (b == null) { look.Draw(null, state, 1, 0, 0); return; }
                int pose''')
old_start=s.index('                var f = poses[pose];\n                bool flip')
old_end=s.index('                var color = state == BossState.Shield')
sub(s[old_start:old_end],'''                var f = poses[pose];
                // 振り向きは一瞬で反転せず、横に縮めて回る
                float facing = look.Facing(b.Dir * f.face);
                bool shaking = state == BossState.ChargeWarn || state == BossState.SlamWarn || state == BossState.Death;
                float footX = Mathf.Round((float)(b.X + b.W / 2)) + (shaking && (b.Time & 2) == 0 ? 1 : 0);
                float footY = Mathf.Round((float)(b.Y + b.H)) + 1;
                renderer.sprite = sprites[pose];
                renderer.flipX = false;
                renderer.transform.position = new Vector3(footX, -footY, 0);
                renderer.transform.localScale = new Vector3(facing, BossLook.Breath(state), 1);
''')
sub('''                renderer.color = color;
            });''','''                renderer.color = color;
                look.Draw(b, state, facing * f.face, footX, footY);
            });''')
open(R+'StageView.cs','w').write(s)
print('applied')
