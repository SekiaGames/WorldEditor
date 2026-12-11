using System;
using ET.OpenWC3.War3Formats;

namespace ET.OpenWC3.Pathing;

// NIpse::CPathingFootprint (vtable 0x6f970be8, 基类 TRefCnt) —— 建筑/可破坏物的 PathTex 接触足迹。
// 字段: +0x8 w / +0xc h / +0x20 字节位图 (addresses/bake.tsv A5)。
// 消费侧 FUN_6f211780 = "世界坐标 → 位图局部格" (含 w/h 交换与符号翻转);
// FUN_6f210d30 = 逐覆盖格回调。native 是"位图对象 + 直读字段", 无查询虚函数。
// PathTex 是静态障碍形状, 不是圆形碰撞半径: 可达性在 32 单位寻路格上对红/不可走像素求值;
// 移动者的量化足迹仍是寻路器里另一套独立的地形净空判定。

[EnableClass]
public sealed class CPathingFootprint
{
    readonly PathingTextureMask _texture;
    readonly int _rotation;
    readonly int _width;
    readonly int _height;
    readonly double _rangeInCells;

    public CPathingFootprint(Vec2 center,PathingTextureMask texture,float range=0f,
        int rotationDegrees=-90,int overlayHandle=0,bool useBuildingRotation=true)
    {
        Center=center;
        _texture=texture??throw new ArgumentNullException(nameof(texture));
        _rotation=PathingOverlayRotation.TextureDegrees(rotationDegrees,useBuildingRotation);
        _width=_rotation%180!=0?texture.Height:texture.Width;
        _height=_rotation%180!=0?texture.Width:texture.Height;
        _rangeInCells=float.IsNaN(range)?1:Math.Floor(Math.Max(0,(double)range)/32)+1;
        OverlayHandle=overlayHandle;
    }

    public Vec2 Center { get; }
    public PathingTextureMask Texture=>_texture;
    public int WidthCells=>_width;
    public int HeightCells=>_height;
    public int OverlayHandle { get; }

    // 到达格集合对目标是纯静态的 (中心/纹理/射程固定), 按"相对格坐标"预计算
    // 成位图, 供世界坐标版与地图格版共用 O(1) 查表, 替代每次 3x3+ 纹理位扫描。
    // A* 展开 (每节点 8 邻域) 与 CLrPath 每帧到达检查都压在这里。
    bool[] _reachCache;
    bool _cacheAttempted;
    const int MaxCachedCells=256*1024;
    int _cacheOffsetX,_cacheOffsetY,_cacheWidth,_cacheHeight;

    bool IsRelativeCellReachable(int relativeX,int relativeY)
    {
        int x=relativeX+_cacheOffsetX,y=relativeY+_cacheOffsetY;
        return (uint)x<(uint)_cacheWidth&&(uint)y<(uint)_cacheHeight
            &&_reachCache[y*_cacheWidth+x];
    }

    void BuildReachCache()
    {
        _cacheAttempted=true;
        double width=_width+2*_rangeInCells,height=_height+2*_rangeInCells;
        // This is only an acceleration cache. Large ranges use the same
        // pixel predicate on demand, never a range-squared allocation.
        if(width*height>MaxCachedCells)return;
        int range=(int)_rangeInCells;
        _cacheOffsetX=range;
        _cacheOffsetY=range;
        _cacheWidth=(int)width;
        _cacheHeight=(int)height;
        _reachCache=new bool[_cacheWidth*_cacheHeight];
        for(int y=-range;y<_height+range;y++)
        for(int x=-range;x<_width+range;x++)
            _reachCache[(y+range)*_cacheWidth+x+range]=EvaluateCell(x,y);
    }

    bool EvaluateCell(double relativeX,double relativeY)
    {
        if(relativeX < -_rangeInCells||relativeX>=_width+_rangeInCells
            ||relativeY < -_rangeInCells||relativeY>=_height+_rangeInCells)return false;
        int minX=(int)Math.Max(0,relativeX-_rangeInCells);
        int minY=(int)Math.Max(0,relativeY-_rangeInCells);
        int maxX=(int)Math.Min(_width-1,relativeX+_rangeInCells);
        int maxY=(int)Math.Min(_height-1,relativeY+_rangeInCells);
        double rangeSquared=_rangeInCells*_rangeInCells;
        for(int y=minY;y<=maxY;y++)
        for(int x=minX;x<=maxX;x++)
        {
            double dx=relativeX-x,dy=relativeY-y;
            if(dx*dx+dy*dy<=rangeSquared
                &&(BitsAtRotated(x,y)&PathingTextureBits.Unwalkable)!=0)return true;
        }
        return false;
    }

    public bool CanReach(Vec2 position)
    {
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y))return false;
        double relativeX=RelativeCell(position.X,Center.X,_width/2);
        double relativeY=RelativeCell(position.Y,Center.Y,_height/2);
        if(!_cacheAttempted)BuildReachCache();
        if(_reachCache==null)return EvaluateCell(relativeX,relativeY);
        if(relativeX < -_cacheOffsetX||relativeX>=_cacheWidth-_cacheOffsetX
            ||relativeY < -_cacheOffsetY||relativeY>=_cacheHeight-_cacheOffsetY)return false;
        return IsRelativeCellReachable((int)relativeX,(int)relativeY);
    }

    static double RelativeCell(float position,float center,int halfSize)
    {
        float cell=(position-center)/32f;
        return Math.Floor(float.IsFinite(cell)?cell:((double)position-center)/32)+halfSize;
    }

    // Movement is continuous while PathTex reach is quantized to 32-unit cells.
    // A terrain sweep can stop at the obstacle edge up to the native 0.49-cell
    // arrival tolerance before the unit centre crosses into the contact cell.
    public bool CanReach(Vec2 position,float tolerance)
    {
        if(CanReach(position))return true;
        tolerance=MathF.Max(0f,tolerance);
        if(tolerance<=0f)return false;
        return CanReach(position+new Vec2(tolerance,0f))
            ||CanReach(position+new Vec2(-tolerance,0f))
            ||CanReach(position+new Vec2(0f,tolerance))
            ||CanReach(position+new Vec2(0f,-tolerance));
    }

    public bool CanReach(CProximityMap map,int cellX,int cellY)
        =>CanReach(new Vec2(map.WorldX(cellX),map.WorldY(cellY)));

    // EP490: original PathTex callbacks insert a type-1 object record at
    // each matching pixel. Coarse target identity is checked on those pixel
    // records, before the same record's blocking state is consumed.
    internal bool HasUnwalkableRecord(CProximityMap map,int cellX,int cellY)
    {
        int x=cellX-map.CellX(Center.X)+_width/2;
        int y=cellY-map.CellY(Center.Y)+_height/2;
        return (BitsAtRotated(x,y)&PathingTextureBits.Unwalkable)!=0;
    }

    public Vec2 NearestReachablePoint(CProximityMap map,Vec2 from,
        MovementType movementType,float collisionSize)
        =>NearestReachablePoint(map,from,movementType,collisionSize,false);

    public Vec2 NearestReachablePoint(CProximityMap map,Vec2 from,
        MovementType movementType,float collisionSize,
        bool preferUnobstructedApproach)
    {
        if(map==null)return Center;
        int centerX=map.CellX(Center.X),centerY=map.CellY(Center.Y);
        double margin=_rangeInCells+Footprint.PathingCells(collisionSize)+1;
        double halfWidth=(_width+1)/2+margin;
        double halfHeight=(_height+1)/2+margin;
        // No off-map cell can pass the static pathability test below.
        if(centerX+halfWidth<0||centerY+halfHeight<0
            ||centerX-halfWidth>map.Width-1||centerY-halfHeight>map.Height-1)return Center;
        int left=(int)Math.Max(0,centerX-halfWidth),right=(int)Math.Min(map.Width-1,centerX+halfWidth);
        int bottom=(int)Math.Max(0,centerY-halfHeight),top=(int)Math.Min(map.Height-1,centerY+halfHeight);
        Vec2 best=Center;
        float bestDistance=float.PositiveInfinity;
        Vec2 bestUnobstructed=Center;
        float bestUnobstructedDistance=float.PositiveInfinity;
        for(int y=bottom;y<=top;y++)
        for(int x=left;x<=right;x++)
        {
            if(!CanReach(map,x,y))continue;
            Vec2 candidate=new(map.WorldX(x),map.WorldY(y));
            // 候选格自身只做 0 碰撞的静态可走检查: 量化 footprint(2x2 锚定
            // 西/南)会在建筑东侧/北侧把整条接触边判成阻挡, 接触环塌缩成
            // 任意预选侧。目标自身的接触 fringe 由寻路层的接触语义豁免。
            if(!map.IsStaticBlockedAlong(candidate,candidate,movementType,0f))
                continue;
            float distance=Vec2.Dist(candidate,from);
            if(distance<bestDistance)
            {
                best=candidate;
                bestDistance=distance;
            }
            if(!preferUnobstructedApproach||distance>=bestUnobstructedDistance
                // Resource and PathTex contact positions deliberately overlap the
                // interaction fringe. Test the centre line here: using the full
                // mover footprint marks every valid departure/arrival as blocked
                // and collapses back to an arbitrary preselected side.
                ||map.IsStaticBlockedAlong(from,candidate,movementType,0f))
                continue;
            bestUnobstructed=candidate;
            bestUnobstructedDistance=distance;
        }
        return preferUnobstructedApproach
            &&bestUnobstructedDistance<float.PositiveInfinity
                ?bestUnobstructed:best;
    }

    PathingTextureBits BitsAtRotated(int x,int y)
    {
        int sourceX=x,sourceY=y;
        // Inverse of original 210d30's pixel walk. Non-square 90/270-degree
        // cases are checked against HarvestReturnNativeReview.json (DLL bytes).
        switch(_rotation)
        {
            case 90: sourceX=y;sourceY=_texture.Height-1-x;break;
            case 180: sourceX=_texture.Width-1-x;sourceY=_texture.Height-1-y;break;
            case 270: sourceX=_texture.Width-1-y;sourceY=x;break;
        }
        if(sourceX<0||sourceX>=_texture.Width||sourceY<0||sourceY>=_texture.Height)
            return PathingTextureBits.None;
        // TerrainGrid.AddPathingOverlay 与寻路纹理用同一套自下而上的坐标行序。
        return _texture.Cells[(_texture.Height-1-sourceY)*_texture.Width+sourceX];
    }
}
