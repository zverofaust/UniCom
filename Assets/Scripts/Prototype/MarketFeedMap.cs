using System;
using System.Collections.Generic;
using UnityEngine;
using Body=UniCom.Prototype.GalaxyChunkPrototype.Body;
using Commodity=UniCom.Prototype.WorldTraffic.Commodity;

namespace UniCom.Prototype
{
    // The market receiver's own map window (#56): one commodity at a time. Beside each star,
    // exports are on the left and imports on the right, as in the market: a bar for the volume
    // and the price outside it.
    // The Galactic receiver shows the galaxy; the Regional one only its range.
    // See Design/UserInterface.md.
    public sealed partial class SpaceMovementPrototype
    {
        private const int ReceiverMapWindow=14;
        // The closest zoom, as a share of the whole view.
        private const float GalacticClosestZoom=.25f, RegionalClosestZoom=.5f;
        private const float FeedMarkerReach=14f, FeedButtonSize=24f;
        private const float FeedBarWidth=5f, FeedBarHeight=16f, FeedBarOffset=5f;
        // The ends of the fixed volume scale: an empty bar and a full one.
        private const float FeedEmptyVolume=5f, FeedFullVolume=2500f;
        private static readonly Color FeedBarBackColour=new Color(.24f,.27f,.30f);
        // How far a price must be from the reference price for the end colour, as a share of it.
        private const float FeedPriceSpread=.5f;
        private static readonly Color FeedLowColour=new Color(.95f,.25f,.2f);
        private static readonly Color FeedMiddleColour=new Color(1f,.85f,.15f);
        private static readonly Color FeedHighColour=new Color(.2f,.95f,.3f);

        private struct FeedListing
        {
            public Body Station;
            public int Quantity, Price;
        }

        private sealed class FeedSystem
        {
            public readonly List<FeedListing> Sellers=new List<FeedListing>();
            public readonly List<FeedListing> Buyers=new List<FeedListing>();
        }

        private bool receiverMapOpen;
        private float receiverMapZoom=1f;
        private Vector2 receiverMapCentre,receiverMapPress;
        private bool receiverMapPanned,receiverMapPressed,receiverMapDragging;

        // The commodity shown, or -1 for none.
        private int feedCommodity=-1;
        private readonly Dictionary<int,FeedSystem> feedSystems=new Dictionary<int,FeedSystem>();
        // Every system in the snapshot, whichever commodity is chosen.
        private readonly HashSet<int> feedReported=new HashSet<int>();
        private int feedMapVersion=-1,feedMapCommodity=-1;

        private bool RegionalMap=>InstalledReceiver==RegionalReceiverId;

        private void ResetMarketFeedMap()
        {
            receiverMapOpen=false;
            feedCommodity=-1;
            feedSystems.Clear();
            feedReported.Clear();
            feedMapVersion=-1;
        }

        private void OpenReceiverMap()
        {
            receiverMapOpen=true;
            sensorExpanded=false;
            starmapExpanded=false;
            receiverMapZoom=1f;
            receiverMapPanned=receiverMapPressed=receiverMapDragging=false;
            RaiseWindow(ReceiverMapWindow);
        }

        // The same size and place as the map inside the expanded Starmap.
        private Rect ReceiverMapRect()=>ExpandedRadarViewport(ExpandedNavigationRect());

        // The middle of the whole view and its width in world units.
        private Vector2 ReceiverMapHome()
        {
            if(!RegionalMap)return galaxy.Bounds.center;
            Vector3 centre=RegionalCentre;
            return new Vector2(centre.x,centre.z);
        }

        private float ReceiverMapExtent()=>RegionalMap?RegionalCoverage*2.1f:
            Mathf.Max(Mathf.Max(galaxy.Bounds.width,galaxy.Bounds.height),galaxy.RingBoundary(3)*2f)*1.05f;

        // The Regional receiver's range is centred where the ship was at the last receipt.
        private Vector3 RegionalCentre=>FeedAvailable?feedCentre:ship.position;

        private bool WithinReceiverMap(int system)=>!RegionalMap||feedSystems.ContainsKey(system)||
            Vector3.Distance(galaxy.Stars[system].Position,RegionalCentre)<=RegionalCoverage;

        private Rect ReceiverMapBounds(Rect map)
        {
            float extent=ReceiverMapExtent();
            float span=extent*receiverMapZoom;
            float shortSide=Mathf.Min(map.width,map.height);
            float width=span*map.width/shortSide,height=span*map.height/shortSide;
            Vector2 home=ReceiverMapHome();
            Vector2 centre=receiverMapPanned?receiverMapCentre:home;
            float limitX=Mathf.Max(0f,(extent-width)*.5f),limitY=Mathf.Max(0f,(extent-height)*.5f);
            centre.x=Mathf.Clamp(centre.x,home.x-limitX,home.x+limitX);
            centre.y=Mathf.Clamp(centre.y,home.y-limitY,home.y+limitY);
            return new Rect(centre.x-width*.5f,centre.y-height*.5f,width,height);
        }

        // Laid over the map: commodities and the chosen one's name top left, close top right,
        // timing bottom left.
        private static Rect FeedCommodityRow(Rect map)=>
            new Rect(map.x+6f,map.y+6f,(CommodityMarket.Names.Length-1)*(FeedButtonSize+2f),FeedButtonSize);

        private static Rect FeedTitleBox(Rect map)=>new Rect(map.x+6f,map.y+34f,200f,20f);

        private static Rect FeedTimerBox(Rect map)=>new Rect(map.x+8f,map.yMax-40f,220f,36f);

        private static Rect FeedCloseButton(Rect map)=>new Rect(map.xMax-28f,map.y+6f,22f,22f);

        private void DrawReceiverMapWindow()
        {
            if(InstalledReceiver==null){receiverMapOpen=false;return;}
            Rect map=ReceiverMapRect();
            DrawOpaqueDockingBackground(map);
            GUI.Box(map,GUIContent.none);
            RefreshMarketFeedMap();
            HandleReceiverMapInput(map);
            Rect bounds=ReceiverMapBounds(map);
            // The shared line drawing clips to this, so it is borrowed and put back.
            Vector2 clip=starmapClipSize;
            starmapClipSize=map.size;
            GUI.BeginGroup(map);
            if(Event.current.type==EventType.Repaint)DrawReceiverMapContents(map,bounds);
            GUI.EndGroup();
            starmapClipSize=clip;
            if(Event.current.type==EventType.Repaint)DrawReceiverMapHover(map,bounds);
            DrawReceiverMapControls(map);
        }

        private void DrawReceiverMapControls(Rect map)
        {
            Rect row=FeedCommodityRow(map);
            Rect hovered=default;
            string hoveredName=null;
            float x=row.x;
            for(int i=0;i<CommodityMarket.Names.Length;i++)
            {
                if(i==(int)Commodity.BlackMarketGoods)continue;
                var button=new Rect(x,row.y,FeedButtonSize,FeedButtonSize);
                x+=FeedButtonSize+2f;
                bool chosen=feedCommodity==i;
                if(GUI.Toggle(button,chosen,GUIContent.none,"Button")!=chosen)feedCommodity=chosen?-1:i;
                DrawCommodityIcon(new Rect(button.x+4f,button.y+4f,16f,16f),i);
                if(button.Contains(Event.current.mousePosition))
                {
                    hovered=button;
                    hoveredName=CommodityMarket.Names[i];
                }
            }
            GUI.Label(FeedTitleBox(map),feedCommodity<0?"Choose a commodity":CommodityMarket.Names[feedCommodity],
                new GUIStyle(GUI.skin.label){fontSize=12,fontStyle=FontStyle.Bold});
            var timing=new GUIStyle(GUI.skin.label){fontSize=12,fontStyle=FontStyle.Italic};
            timing.normal.textColor=new Color(1f,.38f,.32f);
            Rect timer=FeedTimerBox(map);
            GUI.Label(new Rect(timer.x,timer.y,timer.width,18f),FeedAgeText(),timing);
            GUI.Label(new Rect(timer.x,timer.y+17f,timer.width,18f),FeedNextText(),timing);
            if(GUI.Button(FeedCloseButton(map),"X"))receiverMapOpen=false;
            if(hoveredName!=null)DrawHudTooltip(hovered,hoveredName);
        }

        // Gathers the chosen commodity by system.
        private void RefreshMarketFeedMap()
        {
            // A different or unpowered receiver may leave nothing to show.
            int version=FeedAvailable?feedVersion:-1;
            if(feedMapVersion==version&&feedMapCommodity==feedCommodity)return;
            feedMapVersion=version;
            feedMapCommodity=feedCommodity;
            feedSystems.Clear();
            feedReported.Clear();
            if(!FeedAvailable)return;
            foreach(FeedStation entry in marketFeed)
            {
                feedReported.Add(entry.Station.SystemIndex);
                foreach(FeedOrder order in entry.Orders)
                {
                    if((int)order.Commodity!=feedCommodity)continue;
                    int system=entry.Station.SystemIndex;
                    if(!feedSystems.TryGetValue(system,out FeedSystem data))feedSystems[system]=data=new FeedSystem();
                    var listing=new FeedListing{Station=entry.Station,Quantity=order.Quantity,Price=order.Price};
                    (order.StationSells?data.Sellers:data.Buyers).Add(listing);
                }
            }
        }

        private static long TotalQuantity(List<FeedListing> listings)
        {
            long total=0;
            foreach(FeedListing listing in listings)total+=listing.Quantity;
            return total;
        }

        // How full a bar is. The scale is fixed, so bars compare across commodities and
        // snapshots, and proportional steps keep small orders visible.
        private static float FeedFill(long volume)=>
            Mathf.Clamp01(Mathf.Log(Mathf.Max(FeedEmptyVolume,volume)/FeedEmptyVolume)/Mathf.Log(FeedFullVolume/FeedEmptyVolume));

        // Red at 0, through yellow, to green at 1. Shared by the bars and the prices.
        private static Color FeedGradient(float t)
        {
            var low=new Color(.95f,.25f,.2f);
            var middle=new Color(1f,.85f,.15f);
            var high=new Color(.2f,.95f,.3f);
            t=Mathf.Clamp01(t);
            return t<.5f?Color.Lerp(low,middle,t*2f):Color.Lerp(middle,high,t*2f-1f);
        }

        // A grey bar that fills from the bottom with the colour for its volume.
        private void DrawFeedBar(float x,float middle,long volume)
        {
            float filled=FeedFill(volume);
            var back=new Rect(x,middle-FeedBarHeight*.5f,FeedBarWidth,FeedBarHeight);
            DrawRadarLine(new Rect(back.x-1f,back.y-1f,back.width+2f,back.height+2f),Color.black);
            DrawRadarLine(back,FeedBarBackColour);
            float height=Mathf.Max(1f,back.height*filled);
            DrawRadarLine(new Rect(back.x,back.yMax-height,back.width,height),FeedGradient(filled));
        }

        // The best price here, cheapest to buy at or dearest to sell at. Yellow at the reference
        // price, shading to green when better for the player and to red when worse.
        private void DrawFeedPrice(Rect rect,List<FeedListing> listings,bool exports,GUIStyle style)
        {
            int best=listings[0].Price;
            foreach(FeedListing listing in listings)best=exports?Math.Min(best,listing.Price):Math.Max(best,listing.Price);
            float reference=CommodityMarket.ReferencePrice((Commodity)feedCommodity);
            float gain=(exports?reference-best:best-reference)/reference;
            style.normal.textColor=FeedGradient(.5f+gain/(2f*FeedPriceSpread));
            style.alignment=exports?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            GUI.Label(rect,best.ToString("N0")+" ₵/u",style);
        }

        // A soft teal halo behind a star that the snapshot has news of.
        private void DrawFeedHighlight(Vector2 centre)
        {
            Color previous=GUI.color;
            GUI.color=new Color(.25f,.85f,.75f,.28f);
            GUI.DrawTexture(new Rect(centre.x-8f,centre.y-8f,16f,16f),RadarDiscTexture());
            GUI.color=previous;
        }

        private static Vector2 MapPoint(Vector3 position,Rect map,Rect bounds)=>
            new Vector2((position.x-bounds.xMin)/bounds.width*map.width,(bounds.yMax-position.z)/bounds.height*map.height);

        private void DrawReceiverMapContents(Rect map,Rect bounds)
        {
            var inside=new Rect(0,0,map.width,map.height);
            var linkColour=new Color(.48f,.52f,.55f,.45f);
            if(jumpNetwork!=null)foreach(var connection in jumpNetwork.Connections)
            {
                if(!KnownJumpConnection(connection.From,connection.To)||!WithinReceiverMap(connection.From)||!WithinReceiverMap(connection.To))continue;
                Vector2 a=MapPoint(galaxy.Stars[connection.From].Position,map,bounds),b=MapPoint(galaxy.Stars[connection.To].Position,map,bounds);
                if((a.x<0&&b.x<0)||(a.x>map.width&&b.x>map.width)||(a.y<0&&b.y<0)||(a.y>map.height&&b.y>map.height))continue;
                DrawStarmapConnection(a,b,linkColour);
            }
            if(RegionalMap)
            {
                Vector3 centre=RegionalCentre;
                Vector2 previous=MapPoint(centre+Vector3.right*RegionalCoverage,map,bounds);
                for(int i=1;i<=96;i++)
                {
                    float angle=i*Mathf.PI*2/96;
                    Vector2 next=MapPoint(centre+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*RegionalCoverage,map,bounds);
                    // Two segments in every three, for a broken line.
                    if(i%3!=0)DrawStarmapConnection(previous,next,new Color(.32f,.58f,1f,.95f));
                    previous=next;
                }
            }
            var priceStyle=new GUIStyle(GUI.skin.label){fontSize=10};
            foreach(Body star in galaxy.Stars)
            {
                int system=star.SystemIndex;
                if(!KnownStar(system)||!WithinReceiverMap(system))continue;
                Vector2 p=MapPoint(star.Position,map,bounds);
                if(!inside.Contains(p))continue;
                if(feedReported.Contains(system))DrawFeedHighlight(p);
                DrawUnknownStar(p.x,p.y,!showAllStellarObjects&&!exploredSystems.Contains(system));
                if(!feedSystems.TryGetValue(system,out FeedSystem data))continue;
                if(data.Sellers.Count>0)
                {
                    float x=p.x-FeedBarOffset-FeedBarWidth;
                    DrawFeedBar(x,p.y,TotalQuantity(data.Sellers));
                    DrawFeedPrice(new Rect(x-62f,p.y-8f,60f,16f),data.Sellers,true,priceStyle);
                }
                if(data.Buyers.Count>0)
                {
                    float x=p.x+FeedBarOffset;
                    DrawFeedBar(x,p.y,TotalQuantity(data.Buyers));
                    DrawFeedPrice(new Rect(x+FeedBarWidth+2f,p.y-8f,60f,16f),data.Buyers,false,priceStyle);
                }
            }
            Vector2 player=MapPoint(ship.position,map,bounds);
            if(inside.Contains(player))DrawRadarLine(new Rect(player.x-2f,player.y-2f,4f,4f),new Color(.25f,1f,.92f));
        }

        private bool OverFeedControls(Vector2 point,Rect map)=>
            FeedCommodityRow(map).Contains(point)||FeedCloseButton(map).Contains(point);

        // The system with an order of the chosen commodity under the pointer, or -1.
        private int FeedSystemAt(Vector2 pointer,Rect map,Rect bounds)
        {
            int found=-1;
            float best=FeedMarkerReach;
            foreach(var pair in feedSystems)
            {
                if(!KnownStar(pair.Key))continue;
                Vector2 p=MapPoint(galaxy.Stars[pair.Key].Position,map,bounds)+map.position;
                float distance=Vector2.Distance(pointer,p);
                if(distance>best)continue;
                best=distance;
                found=pair.Key;
            }
            return found;
        }

        private void DrawReceiverMapHover(Rect map,Rect bounds)
        {
            Vector2 mouse=Event.current.mousePosition;
            if(receiverMapDragging||!map.Contains(mouse)||OverFeedControls(mouse,map)||OverGlobalDevtools(mouse))return;
            int system=FeedSystemAt(mouse,map,bounds);
            if(system<0)return;
            var lines=new List<string>();
            foreach(FeedListing listing in feedSystems[system].Sellers)lines.Add(FeedLine(listing,"exports"));
            foreach(FeedListing listing in feedSystems[system].Buyers)lines.Add(FeedLine(listing,"imports"));
            string text=string.Join("\n",lines);
            var style=new GUIStyle(GUI.skin.label){fontSize=11};
            float width=0;
            foreach(string line in lines)width=Mathf.Max(width,style.CalcSize(new GUIContent(line)).x);
            width+=14f;
            float height=style.CalcHeight(new GUIContent(text),width)+8f;
            var tip=new Rect(Mathf.Clamp(mouse.x+14f,0f,Mathf.Max(0f,Screen.width-width)),
                Mathf.Clamp(mouse.y+14f,0f,Mathf.Max(0f,Screen.height-height)),width,height);
            DrawOpaqueDockingBackground(tip);
            GUI.Box(tip,GUIContent.none);
            GUI.Label(new Rect(tip.x+7f,tip.y+4f,tip.width-10f,tip.height-6f),text,style);
        }

        private static string FeedLine(FeedListing listing,string verb)=>
            listing.Station.Name+" "+verb+" "+listing.Quantity.ToString("N0")+" at "+listing.Price.ToString("N0")+" ₵/u";

        // Wheel zooms and dragging pans.
        private void HandleReceiverMapInput(Rect map)
        {
            Event e=Event.current;
            bool inside=map.Contains(e.mousePosition)&&!OverFeedControls(e.mousePosition,map)&&!OverGlobalDevtools(e.mousePosition);
            if(e.type==EventType.ScrollWheel&&inside)
            {
                float closest=RegionalMap?RegionalClosestZoom:GalacticClosestZoom;
                receiverMapZoom=Mathf.Clamp(receiverMapZoom*Mathf.Pow(1.12f,e.delta.y),closest,1f);
                e.Use();
            }
            else if(e.type==EventType.MouseDown&&e.button==0&&inside)
            {
                receiverMapPressed=true;
                receiverMapDragging=false;
                receiverMapPress=e.mousePosition;
                e.Use();
            }
            else if(e.type==EventType.MouseDrag&&e.button==0&&receiverMapPressed)
            {
                Vector2 movement=e.delta;
                if(!receiverMapDragging)
                {
                    movement=e.mousePosition-receiverMapPress;
                    receiverMapDragging=movement.sqrMagnitude>=16f;
                }
                if(receiverMapDragging)
                {
                    Rect bounds=ReceiverMapBounds(map);
                    receiverMapCentre=bounds.center+new Vector2(-movement.x*bounds.width/map.width,movement.y*bounds.height/map.height);
                    receiverMapPanned=true;
                    receiverMapCentre=ReceiverMapBounds(map).center;
                }
                e.Use();
            }
            else if(e.type==EventType.MouseUp&&e.button==0&&receiverMapPressed)
            {
                receiverMapPressed=receiverMapDragging=false;
                e.Use();
            }
        }
    }
}
