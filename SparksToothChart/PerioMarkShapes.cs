// PERIO-MARKS (docs/specs/perio-marks.md): the shapes of the four marks of a perio site, the same in the Perio Chart's grid, its print and the graphical chart, so that a mark is known by its shape where its color
// does not say it: to a color-blind reader, and on a print in gray. Pure geometry, without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using OpenPmsDentalBusiness;

namespace SparksToothChart {
	public static class PerioMarkShapes {
		///<summary>The marks in the order in which they stand at a site, from the left: that of the window's buttons, and of the four places that they had before.</summary>
		public static readonly BleedingFlags[] ArrayInOrder=new[] { BleedingFlags.Plaque,BleedingFlags.Calculus,BleedingFlags.Blood,BleedingFlags.Suppuration };
		private const int SEGMENTS=20;
		private const float RADIUS_HOLE=.17f;

		///<summary>Polygons in a box from 0,0 at the top left to 1,1 at the bottom right; the mark is all of them together. Plaque: a solid block. Calculus: two blocks, one above the other. Bleeding: a drop. Suppuration:
		///a ring, without its hole (isSolid) where the box is too small to show one. inset: the same mark so much thinner on every side, for its color within a darker edge.</summary>
		public static List<PointF[]> Get(BleedingFlags bleedingFlag,bool isSolid,float inset=0f) {
			List<PointF[]> listPolygons=new List<PointF[]>();
			switch(bleedingFlag) {
				case BleedingFlags.Plaque:
					listPolygons.Add(MakeBlock(0f,1f,inset));
					break;
				case BleedingFlags.Calculus:
					listPolygons.Add(MakeBlock(0f,.38f,inset));
					listPolygons.Add(MakeBlock(.62f,1f,inset));
					break;
				case BleedingFlags.Blood:
					listPolygons.Add(MakeDrop(inset));
					break;
				case BleedingFlags.Suppuration:
					if(isSolid) {
						listPolygons.Add(MakeCircle(.5f-inset));
						break;
					}
					PointF[] arrayOuter=MakeCircle(.5f-inset);
					PointF[] arrayInner=MakeCircle(RADIUS_HOLE+inset);
					for(int i=0;i<SEGMENTS;i++) {
						int next=(i+1)%SEGMENTS;
						listPolygons.Add(new PointF[] { arrayOuter[i],arrayOuter[next],arrayInner[next],arrayInner[i] });
					}
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(bleedingFlag));
			}
			return listPolygons;
		}

		///<summary>The lines around the mark, in the same box: of a ring the outer and the inner one.</summary>
		public static List<PointF[]> GetEdges(BleedingFlags bleedingFlag,bool isSolid) {
			if(bleedingFlag==BleedingFlags.Suppuration && !isSolid) {
				return new List<PointF[]> { MakeCircle(.5f),MakeCircle(RADIUS_HOLE) };
			}
			return Get(bleedingFlag,isSolid);
		}

		private static PointF[] MakeBlock(float top,float bottom,float inset) {
			return new PointF[] { new PointF(inset,top+inset),new PointF(1f-inset,top+inset),new PointF(1f-inset,bottom-inset),new PointF(inset,bottom-inset) };
		}

		private static PointF[] MakeCircle(float radius) {
			PointF[] arrayPoints=new PointF[SEGMENTS];
			for(int i=0;i<SEGMENTS;i++) {
				double angle=2*Math.PI*i/SEGMENTS;
				arrayPoints[i]=new PointF(.5f+radius*(float)Math.Cos(angle),.5f+radius*(float)Math.Sin(angle));
			}
			return arrayPoints;
		}

		///<summary>A point at the top, and a round bottom as wide as the box.</summary>
		private static PointF[] MakeDrop(float inset) {
			List<PointF> listPoints=new List<PointF> { new PointF(.5f,0f) };
			const float radiusY=.34f;
			double angleSide=Math.Asin(radiusY/(1f-radiusY));//where a line from the point touches the round part
			for(int i=0;i<=SEGMENTS;i++) {//from the right by the bottom to the left
				double angle=-angleSide+(Math.PI+2*angleSide)*i/SEGMENTS;
				listPoints.Add(new PointF(.5f+.5f*(float)Math.Cos(angle),1f-radiusY+radiusY*(float)Math.Sin(angle)));
			}
			float scale=1f-2f*inset;
			return listPoints.ConvertAll(x => new PointF(.5f+(x.X-.5f)*scale,(1f-radiusY)+(x.Y-(1f-radiusY))*scale)).ToArray();
		}
	}
}
