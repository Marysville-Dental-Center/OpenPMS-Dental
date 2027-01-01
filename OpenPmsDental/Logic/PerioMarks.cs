// PERIO-MARKS (docs/specs/perio-marks.md): the marks for plaque, calculus, bleeding and suppuration above a number of the Perio Chart's grid, on its print and on the window's buttons.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using OpenPmsDentalBusiness;
using SparksToothChart;

namespace OpenPmsDental {
	///<summary>The practice's own colors for the four marks (Setup > Definitions > Misc Colors).</summary>
	public readonly struct PerioMarkColors {
		public Color Plaque { get; }
		public Color Calculus { get; }
		public Color Blood { get; }
		public Color Suppuration { get; }

		public PerioMarkColors(Color plaque,Color calculus,Color blood,Color suppuration) {
			Plaque=plaque;
			Calculus=calculus;
			Blood=blood;
			Suppuration=suppuration;
		}

		public Color Get(BleedingFlags bleedingFlag) {
			switch(bleedingFlag) {
				case BleedingFlags.Plaque: return Plaque;
				case BleedingFlags.Calculus: return Calculus;
				case BleedingFlags.Blood: return Blood;
				default: return Suppuration;
			}
		}
	}

	public static class PerioMarks {
		///<summary>A mark narrower than this many pixels is drawn without the darker edge, which would take its color; and a ring as a dot, for it would close up.</summary>
		private const float EDGE_MIN=6.5f;

		///<summary>The boxes of a site's marks, in their order, within the room above its number: as large as that allows, so one mark alone is the largest, and never wider than high.</summary>
		public static List<(BleedingFlags bleedingFlag,RectangleF rectangleF)> GetBoxes(RectangleF rectangleFRoom,BleedingFlags bleedingFlags) {
			List<BleedingFlags> listFlags=PerioMarkShapes.ArrayInOrder.Where(x => (bleedingFlags & x)==x).ToList();
			List<(BleedingFlags,RectangleF)> listBoxes=new List<(BleedingFlags,RectangleF)>();
			if(listFlags.Count==0) {
				return listBoxes;
			}
			float gap=rectangleFRoom.Width<20 ? 0 : rectangleFRoom.Width/20f;//in the smallest chart every pixel is the marks'
			float width=Math.Min(rectangleFRoom.Height,(rectangleFRoom.Width-gap*(listFlags.Count-1))/listFlags.Count);
			float x=rectangleFRoom.X+(rectangleFRoom.Width-width*listFlags.Count-gap*(listFlags.Count-1))/2f;
			foreach(BleedingFlags bleedingFlag in listFlags) {
				listBoxes.Add((bleedingFlag,new RectangleF(x,rectangleFRoom.Y,width,rectangleFRoom.Height)));
				x+=width+gap;
			}
			return listBoxes;
		}

		public static void Draw(Graphics g,RectangleF rectangleFRoom,BleedingFlags bleedingFlags,PerioMarkColors perioMarkColors) {
			foreach((BleedingFlags bleedingFlag,RectangleF rectangleF) in GetBoxes(rectangleFRoom,bleedingFlags)) {
				DrawOne(g,rectangleF,bleedingFlag,perioMarkColors.Get(bleedingFlag));
			}
		}

		///<summary>The mark on white inside a button's border, as it stands on the chart.</summary>
		public static void DrawOnButton(Graphics g,Rectangle rectangle,BleedingFlags bleedingFlag,Color color) {
			rectangle.Inflate(-1,-1);
			g.FillRectangle(Brushes.White,rectangle);
			float size=rectangle.Width-1f;
			DrawOne(g,new RectangleF(rectangle.X+.5f,rectangle.Y+(rectangle.Height-size)/2f,size,size),bleedingFlag,color);
		}

		///<summary>One mark that fills its box; the ring stays round. A thin edge in a darker shade of the same color keeps a light color, such as yellow, apart from the white paper.</summary>
		public static void DrawOne(Graphics g,RectangleF rectangleF,BleedingFlags bleedingFlag,Color color) {
			if(bleedingFlag==BleedingFlags.Suppuration && rectangleF.Height>rectangleF.Width) {
				rectangleF=new RectangleF(rectangleF.X,rectangleF.Y+(rectangleF.Height-rectangleF.Width)/2f,rectangleF.Width,rectangleF.Width);
			}
			PointF[] arrayWidth=new[] { new PointF(0,0),new PointF(rectangleF.Width,0) };
			g.TransformPoints(CoordinateSpace.Device,CoordinateSpace.World,arrayWidth);//the printer's dots on paper
			bool isSmall=arrayWidth[1].X-arrayWidth[0].X<EDGE_MIN;
			float widthEdge=isSmall ? 0 : Math.Min(rectangleF.Width,rectangleF.Height)*.1f;
			rectangleF.Inflate(-widthEdge/2f,-widthEdge/2f);
			using GraphicsPath graphicsPath=new GraphicsPath(FillMode.Alternate);//of a ring the hole stays free
			foreach(PointF[] arrayPoints in PerioMarkShapes.GetEdges(bleedingFlag,isSmall)) {
				graphicsPath.AddPolygon(arrayPoints.Select(x => new PointF(rectangleF.X+x.X*rectangleF.Width,rectangleF.Y+x.Y*rectangleF.Height)).ToArray());
			}
			GraphicsState graphicsState=g.Save();
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.PixelOffsetMode=PixelOffsetMode.Half;//a block on whole pixels is sharp, and nothing spills over the line above
			using SolidBrush brush=new SolidBrush(color);
			g.FillPath(brush,graphicsPath);
			if(!isSmall) {
				using Pen pen=new Pen(Color.FromArgb(color.R*6/10,color.G*6/10,color.B*6/10),widthEdge) { LineJoin=LineJoin.Round };
				g.DrawPath(pen,graphicsPath);
			}
			g.Restore(graphicsState);
		}
	}
}
