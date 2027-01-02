// VIEW-DRAG (docs/specs/tooth-chart-view.md, section 1.1): where the buttons and the words of a turned chart stand. At the chart's usual proportions no place is free of everything a chart can hold, so in the
// normal view nothing stands over it there; a chart that is wider, as the big window's on most screens, has room at its sides, and one that is taller above the front teeth.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Drawing;
using SparksToothChart.Wpf3D;

namespace SparksToothChart {
	///<summary>Arithmetic only, in the chart's pixels.</summary>
	public static class ToothChartViewPlaces {
		///<summary>How far the front teeth reach above the chart's usual proportions, in mm: the crowns of permanent teeth that have not come through yet, over primary ones.</summary>
		private const float FRONT_TEETH_ABOVE_MM=7.5f;
		///<summary>The part of the chart's width over the front teeth where nothing else reaches as high.</summary>
		private const float FRONT_TEETH_WIDTH=0.26f;
		///<summary>How far the last teeth can reach beyond the chart's usual proportions at the sides, in mm: third molars that were moved away from the others.</summary>
		private const float LAST_TEETH_BESIDE_MM=8f;

		///<summary>The places of the two buttons. True when they cover nothing, whatever is on the teeth: then they may stand there in the normal view too. Otherwise they are in the upper corners and no higher than
		///the back teeth's roots leave free.</summary>
		public static bool GetButtons(ToothChartData toothChartData,Size sizeButton,int heightButtonLow,int gap,out Rectangle rectangleLeft,out Rectangle rectangleRight) {
			Size size=toothChartData.SizeControl;
			if(toothChartData.RectTarget.X-LAST_TEETH_BESIDE_MM*toothChartData.ScaleMmToPix>=sizeButton.Width+gap) {
				rectangleLeft=new Rectangle(new Point(gap,gap),sizeButton);
				rectangleRight=new Rectangle(new Point(size.Width-gap-sizeButton.Width,gap),sizeButton);
				return true;
			}
			int widthBoth=2*sizeButton.Width+gap;
			if(toothChartData.RectTarget.Y-FRONT_TEETH_ABOVE_MM*toothChartData.ScaleMmToPix>=sizeButton.Height+gap && size.Width*FRONT_TEETH_WIDTH>=widthBoth) {
				rectangleLeft=new Rectangle(new Point((size.Width-widthBoth)/2,gap),sizeButton);
				rectangleRight=new Rectangle(new Point(rectangleLeft.Right+gap,gap),sizeButton);
				return true;
			}
			ToothScene scene=ToothSceneBuilder.Build(toothChartData);//the normal view: zoomed, the numbers go under the buttons and away again
			rectangleLeft=Rectangle.Empty;
			rectangleRight=Rectangle.Empty;
			foreach(int y in new[] { 0,size.Height-heightButtonLow,0 }) {//at the foot only for a watch that is at the head and not there
				rectangleLeft=new Rectangle(0,y,sizeButton.Width,heightButtonLow);
				rectangleRight=new Rectangle(size.Width-sizeButton.Width-(y==0 ? 0 : heightButtonLow),y,sizeButton.Width,heightButtonLow);//the Chart module's grip for the chart's size is in the lower corner
				if(!IsMarkAt(scene,rectangleLeft) && !IsMarkAt(scene,rectangleRight)) {
					break;
				}
			}
			return false;
		}

		///<summary>A number, a watch, or a text of a tooth.</summary>
		private static bool IsMarkAt(ToothScene scene,Rectangle rectangle) {
			foreach(ToothSceneItem2D item in scene.Items2D) {
				if(item.Kind==ChartItem2DKind.Text && rectangle.IntersectsWith(new Rectangle(item.Origin,new Size(item.WidthPixels,item.Font.Height)))) {
					return true;
				}
			}
			return false;
		}

		///<summary>The first of the places that is not taken and where no mark of the chart stands; if there is none, the first that is not taken.</summary>
		public static Rectangle GetFree(ToothScene scene,IList<Rectangle> listPlaces,IList<Rectangle> listTaken) {
			List<Rectangle> listLeft=new List<Rectangle>();
			foreach(Rectangle rectangle in listPlaces) {
				bool isTaken=false;
				foreach(Rectangle rectangleTaken in listTaken) {
					isTaken|=rectangle.IntersectsWith(rectangleTaken);
				}
				if(isTaken) {
					continue;
				}
				if(!IsMarkAt(scene,rectangle)) {
					return rectangle;
				}
				listLeft.Add(rectangle);
			}
			return listLeft.Count>0 ? listLeft[0] : listPlaces[0];
		}
	}
}
