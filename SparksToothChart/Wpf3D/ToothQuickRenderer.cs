// VIEW-DRAG (docs/specs/tooth-chart-view.md, section 4): a quick picture of the WPF chart's scene while the chart is turned with the mouse. The renderer's smoothed picture takes a third to half a second and the
// live view a tenth, which is no dragging. This one is plain arithmetic on the processor: the same models, transforms, light and materials, drawn twice as fine and averaged, and GDI+ for what lies over the
// teeth. When the mouse is let go, the chart's own picture takes its place. It also knows which tooth each point shows, so a click on a turned tooth chooses the one that is seen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SparksToothChart.Wpf3D {
	///<summary>Draws a ToothScene without WPF. Every picture is made anew; the models are kept for the process. From any thread.</summary>
	public static class ToothQuickRenderer {
		///<summary>Points to a pixel, across and down: smooth edges. 1 is for a computer that cannot keep up with the hand.</summary>
		public const int FINENESS_USUAL=2;
		private const int ROWS_PER_BAND=32;
		///<summary>The light's direction turned round, as ToothChartRenderer.CreateLight has it (0.5,-0.2,-1), and half way between it and the eye.</summary>
		private static readonly float[] _arrayLight=Normalize(-0.5f,0.2f,1f);
		private static readonly float[] _arrayHalf=Normalize(_arrayLight[0],_arrayLight[1],_arrayLight[2]+1f);
		private static readonly Dictionary<string,QuickMesh[]> _dictMeshes=new Dictionary<string,QuickMesh[]>();
		private static readonly object _lock=new object();

		///<summary>The picture of the teeth, without what lies over them.</summary>
		public static ToothQuickPicture Render(ToothScene scene,int fineness=FINENESS_USUAL) {
			int width=scene.Size.Width*fineness;
			int height=scene.Size.Height*fineness;
			float[] arrayRed=new float[width*height];
			float[] arrayGreen=new float[width*height];
			float[] arrayBlue=new float[width*height];
			short[] arrayItems=new short[width*height];
			List<QuickItem> listUnder=Prepare(scene,scene.Items3DUnder,width,height);
			List<QuickItem> listItems=Prepare(scene,scene.Items3D,width,height);
			int countBands=(height+ROWS_PER_BAND-1)/ROWS_PER_BAND;
			Parallel.For(0,countBands,band => {
				int rowFirst=band*ROWS_PER_BAND;
				int rowLast=Math.Min(height,rowFirst+ROWS_PER_BAND)-1;
				float[] arrayDepths=new float[width*(rowLast-rowFirst+1)];
				for(int i=rowFirst*width;i<(rowLast+1)*width;i++) {
					arrayRed[i]=scene.ColorBackground.R;
					arrayGreen[i]=scene.ColorBackground.G;
					arrayBlue[i]=scene.ColorBackground.B;
					arrayItems[i]=-1;
				}
				Clear(arrayDepths);
				foreach(QuickItem item in listUnder) {
					item.Draw(rowFirst,rowLast,width,arrayDepths,arrayRed,arrayGreen,arrayBlue,null,0);
				}
				Clear(arrayDepths);//the opaque teeth cover those beneath whatever their depth (ToothScene.Items3DUnder)
				for(int i=0;i<listItems.Count;i++) {
					listItems[i].Draw(rowFirst,rowLast,width,arrayDepths,arrayRed,arrayGreen,arrayBlue,arrayItems,(short)listItems[i].Index);
				}
			});
			return new ToothQuickPicture(scene,Average(scene.Size,fineness,arrayRed,arrayGreen,arrayBlue),GetItemsShown(scene.Size,fineness,arrayItems));
		}

		private static void Clear(float[] arrayDepths) {
			for(int i=0;i<arrayDepths.Length;i++) {
				arrayDepths[i]=float.NegativeInfinity;
			}
		}

		private static int[] Average(Size size,int fineness,float[] arrayRed,float[] arrayGreen,float[] arrayBlue) {
			int[] arrayPixels=new int[size.Width*size.Height];
			int width=size.Width*fineness;
			float part=1f/(fineness*fineness);
			Parallel.For(0,size.Height,row => {
				for(int column=0;column<size.Width;column++) {
					float red=0;
					float green=0;
					float blue=0;
					for(int y=0;y<fineness;y++) {
						int index=(row*fineness+y)*width+column*fineness;
						for(int x=0;x<fineness;x++) {
							red+=arrayRed[index+x];
							green+=arrayGreen[index+x];
							blue+=arrayBlue[index+x];
						}
					}
					arrayPixels[row*size.Width+column]=unchecked((int)0xFF000000)|(ToByte(red*part)<<16)|(ToByte(green*part)<<8)|ToByte(blue*part);
				}
			});
			return arrayPixels;
		}

		private static short[] GetItemsShown(Size size,int fineness,short[] arrayItems) {
			short[] arrayShown=new short[size.Width*size.Height];
			for(int row=0;row<size.Height;row++) {
				for(int column=0;column<size.Width;column++) {
					arrayShown[row*size.Width+column]=arrayItems[row*fineness*size.Width*fineness+column*fineness];
				}
			}
			return arrayShown;
		}

		private static int ToByte(float value) {
			return value<=0 ? 0 : value>=255 ? 255 : (int)(value+0.5f);
		}

		private static float[] Normalize(float x,float y,float z) {
			float length=(float)Math.Sqrt(x*x+y*y+z*z);
			return new[] { x/length,y/length,z/length };
		}

		#region Models
		private static QuickMesh GetMesh(string toothId,int indexGroup) {
			QuickMesh[] arrayMeshes;
			lock(_lock) {
				if(!_dictMeshes.TryGetValue(toothId,out arrayMeshes)) {
					arrayMeshes=toothId==ToothSceneShapes.Box ? new[] { QuickMesh.CreateBox() } : QuickMesh.CreateTooth(ToothGraphic.CreateModel(toothId));
					_dictMeshes[toothId]=arrayMeshes;
				}
			}
			return indexGroup<0 || indexGroup>=arrayMeshes.Length ? null : arrayMeshes[indexGroup];
		}

		///<summary>One group of a model: three numbers for each corner's place and normal, three corners for each triangle, wound to agree with the normals (ToothMeshWinding).</summary>
		private sealed class QuickMesh {
			public float[] ArrayPlaces;
			public float[] ArrayNormals;
			public int[] ArrayTriangles;

			public static QuickMesh[] CreateTooth(ToothGraphic toothGraphic) {
				QuickMesh[] arrayMeshes=new QuickMesh[toothGraphic.Groups.Count];
				for(int g=0;g<arrayMeshes.Length;g++) {
					int[] arrayWound=ToothMeshWinding.GetWoundTriangles(toothGraphic,g);
					Dictionary<int,int> dictLocal=new Dictionary<int,int>();
					List<float> listPlaces=new List<float>();
					List<float> listNormals=new List<float>();
					int[] arrayLocal=new int[arrayWound.Length];
					for(int i=0;i<arrayWound.Length;i++) {
						int indexLocal;
						if(!dictLocal.TryGetValue(arrayWound[i],out indexLocal)) {
							indexLocal=dictLocal.Count;
							dictLocal[arrayWound[i]]=indexLocal;
							VertexNormal vertexNormal=toothGraphic.VertexNormals[arrayWound[i]];
							listPlaces.AddRange(new[] { vertexNormal.Vertex.X,vertexNormal.Vertex.Y,vertexNormal.Vertex.Z });
							listNormals.AddRange(new[] { vertexNormal.Normal.X,vertexNormal.Normal.Y,vertexNormal.Normal.Z });
						}
						arrayLocal[i]=indexLocal;
					}
					arrayMeshes[g]=new QuickMesh { ArrayPlaces=listPlaces.ToArray(),ArrayNormals=listNormals.ToArray(),ArrayTriangles=arrayLocal };
				}
				return arrayMeshes;
			}

			///<summary>ToothSceneShapes.Box: one mm on each side, centred on the origin.</summary>
			public static QuickMesh CreateBox() {
				List<float> listPlaces=new List<float>();
				List<float> listNormals=new List<float>();
				List<int> listTriangles=new List<int>();
				for(int axis=0;axis<3;axis++) {
					foreach(float side in new[] { -1f,1f }) {
						int first=listPlaces.Count/3;
						foreach(float[] arrayCorner in new[] { new[] { -1f,-1f },new[] { 1f,-1f },new[] { 1f,1f },new[] { -1f,1f } }) {
							float[] arrayPlace=new float[3];
							float[] arrayNormal=new float[3];
							arrayPlace[axis]=side/2f;
							arrayPlace[(axis+1)%3]=arrayCorner[0]*side/2f;//the other way round on the far side, so that it is wound as seen from outside
							arrayPlace[(axis+2)%3]=arrayCorner[1]/2f;
							arrayNormal[axis]=side;
							listPlaces.AddRange(arrayPlace);
							listNormals.AddRange(arrayNormal);
						}
						listTriangles.AddRange(new[] { first,first+1,first+2,first,first+2,first+3 });
					}
				}
				return new QuickMesh { ArrayPlaces=listPlaces.ToArray(),ArrayNormals=listNormals.ToArray(),ArrayTriangles=listTriangles.ToArray() };
			}
		}
		#endregion Models

		#region Drawing
		private static List<QuickItem> Prepare(ToothScene scene,IReadOnlyList<ToothSceneItem3D> listItems,int width,int height) {
			QuickItem[] arrayItems=new QuickItem[listItems.Count];
			Parallel.For(0,listItems.Count,i => {
				QuickMesh quickMesh=GetMesh(listItems[i].ToothId,listItems[i].GroupIndex);
				if(quickMesh!=null && quickMesh.ArrayTriangles.Length>0) {
					arrayItems[i]=new QuickItem(scene,listItems[i],i,quickMesh,width,height);
				}
			});
			List<QuickItem> listPrepared=new List<QuickItem>(arrayItems.Length);
			foreach(QuickItem quickItem in arrayItems) {
				if(quickItem!=null) {
					listPrepared.Add(quickItem);
				}
			}
			return listPrepared;
		}

		///<summary>One item of the scene in the picture's points: each corner's place, depth and lit colour.</summary>
		private sealed class QuickItem {
			public readonly int Index;
			private readonly int[] _arrayTriangles;
			private readonly float[] _x;
			private readonly float[] _y;
			private readonly float[] _z;
			private readonly float[] _red;
			private readonly float[] _green;
			private readonly float[] _blue;
			private readonly float _alpha;
			private readonly bool _isReversed;
			private readonly float _top=float.MaxValue;
			private readonly float _bottom=float.MinValue;

			public QuickItem(ToothScene scene,ToothSceneItem3D item,int index,QuickMesh quickMesh,int width,int height) {
				Index=index;
				_arrayTriangles=quickMesh.ArrayTriangles;
				_isReversed=item.IsReversed;
				_alpha=item.Color.A/255f;
				int count=quickMesh.ArrayPlaces.Length/3;
				_x=new float[count];
				_y=new float[count];
				_z=new float[count];
				_red=new float[count];
				_green=new float[count];
				_blue=new float[count];
				float scale=width/scene.WidthProjection;
				float light=ToothScene.LightIntensity*scene.DiffuseFactor;
				for(int i=0;i<count;i++) {
					item.Transform.TransformCoordinate(quickMesh.ArrayPlaces[i*3],quickMesh.ArrayPlaces[i*3+1],quickMesh.ArrayPlaces[i*3+2],out float x,out float y,out float z);
					_x[i]=(x-scene.CameraCenterX)*scale+width*0.5f;
					_y[i]=height*0.5f-(y-scene.CameraCenterY)*scale;
					_z[i]=z;
					_top=Math.Min(_top,_y[i]);
					_bottom=Math.Max(_bottom,_y[i]);
					float bright=1f;
					float shine=0f;
					if(!item.IsFlat) {
						item.Transform.TransformNormalVector(quickMesh.ArrayNormals[i*3],quickMesh.ArrayNormals[i*3+1],quickMesh.ArrayNormals[i*3+2],out float nx,out float ny,out float nz);
						float length=(float)Math.Sqrt(nx*nx+ny*ny+nz*nz);
						float facing=length==0 ? 0 : Math.Max(0,(nx*_arrayLight[0]+ny*_arrayLight[1]+nz*_arrayLight[2])/length);
						bright=scene.EmissiveFactor+light*facing;
						if(facing>0) {
							float half=Math.Max(0,(nx*_arrayHalf[0]+ny*_arrayHalf[1]+nz*_arrayHalf[2])/length);
							shine=half<0.9f ? 0 : 255f*item.Specular*ToothScene.LightIntensity*(float)Math.Pow(half,ToothScene.SpecularPower);
						}
					}
					_red[i]=Math.Min(255f,item.Color.R*bright+shine);
					_green[i]=Math.Min(255f,item.Color.G*bright+shine);
					_blue[i]=Math.Min(255f,item.Color.B*bright+shine);
				}
			}

			///<summary>The rows from rowFirst to rowLast. Only triangles that face the eye (WPF draws no backs).</summary>
			public void Draw(int rowFirst,int rowLast,int width,float[] arrayDepths,float[] arrayRed,float[] arrayGreen,float[] arrayBlue,short[] arrayItems,short number) {
				if(_bottom<rowFirst || _top>rowLast+1) {
					return;
				}
				for(int t=0;t+2<_arrayTriangles.Length;t+=3) {
					int a=_arrayTriangles[t];
					int b=_arrayTriangles[_isReversed ? t+2 : t+1];
					int c=_arrayTriangles[_isReversed ? t+1 : t+2];
					float xa=_x[a],ya=_y[a],xb=_x[b],yb=_y[b],xc=_x[c],yc=_y[c];
					float area=(xb-xa)*(yc-ya)-(xc-xa)*(yb-ya);
					if(area>=0) {
						continue;
					}
					int top=Math.Max(rowFirst,(int)Math.Min(ya,Math.Min(yb,yc)));
					int bottom=Math.Min(rowLast,(int)Math.Max(ya,Math.Max(yb,yc)));
					int left=Math.Max(0,(int)Math.Min(xa,Math.Min(xb,xc)));
					int right=Math.Min(width-1,(int)Math.Max(xa,Math.Max(xb,xc)));
					float perArea=1f/area;
					float stepA=-(yc-yb)*perArea;
					float stepB=-(ya-yc)*perArea;
					for(int row=top;row<=bottom;row++) {
						float y=row+0.5f;
						float partA=((xb-left-0.5f)*(yc-y)-(xc-left-0.5f)*(yb-y))*perArea;
						float partB=((xc-left-0.5f)*(ya-y)-(xa-left-0.5f)*(yc-y))*perArea;
						int index=row*width+left;
						int indexDepth=(row-rowFirst)*width+left;
						for(int column=left;column<=right;column++,index++,indexDepth++,partA+=stepA,partB+=stepB) {
							float partC=1f-partA-partB;
							if(partA<0 || partB<0 || partC<0) {
								continue;
							}
							float depth=partA*_z[a]+partB*_z[b]+partC*_z[c];
							if(depth<=arrayDepths[indexDepth]) {
								continue;
							}
							arrayDepths[indexDepth]=depth;
							float red=partA*_red[a]+partB*_red[b]+partC*_red[c];
							float green=partA*_green[a]+partB*_green[b]+partC*_green[c];
							float blue=partA*_blue[a]+partB*_blue[b]+partC*_blue[c];
							if(_alpha<1f) {
								red=arrayRed[index]+(red-arrayRed[index])*_alpha;
								green=arrayGreen[index]+(green-arrayGreen[index])*_alpha;
								blue=arrayBlue[index]+(blue-arrayBlue[index])*_alpha;
							}
							arrayRed[index]=red;
							arrayGreen[index]=green;
							arrayBlue[index]=blue;
							if(arrayItems!=null) {
								arrayItems[index]=number;
							}
						}
					}
				}
			}
		}
		#endregion Drawing
	}

	///<summary>What ToothQuickRenderer drew.</summary>
	public sealed class ToothQuickPicture {
		private readonly ToothScene _scene;
		private readonly int[] _arrayPixels;
		private readonly short[] _arrayItems;
		private ToothQuickPicture _pictureMixed;

		public ToothQuickPicture(ToothScene scene,int[] arrayPixels,short[] arrayItems) {
			_scene=scene;
			_arrayPixels=arrayPixels;
			_arrayItems=arrayItems;
		}

		///<summary>The tooth that is seen at the point, "" where none is: the background, or a tooth that has not come through, which is drawn pale.</summary>
		public string GetToothAt(Point point) {
			if(point.X<0 || point.Y<0 || point.X>=_scene.Size.Width || point.Y>=_scene.Size.Height) {
				return "";
			}
			int index=_arrayItems[point.Y*_scene.Size.Width+point.X];
			if(index<0) {
				return "";
			}
			return GetToothShown(_scene.Items3D[index]);
		}

		///<summary>True where neither a tooth nor a number is.</summary>
		public bool IsBackgroundAt(Point point) {
			if(point.X<0 || point.Y<0 || point.X>=_scene.Size.Width || point.Y>=_scene.Size.Height || _arrayItems[point.Y*_scene.Size.Width+point.X]>=0) {
				return false;
			}
			foreach(ToothSceneItem2D item in _scene.Items2D) {
				if(item.Kind==ChartItem2DKind.Text && new Rectangle(item.Origin.X,item.Origin.Y,item.WidthPixels,item.Font.Height).Contains(point)) {
					return false;
				}
			}
			return true;
		}

		///<summary>Half this picture, half the other (ToothChartWrapper.SetPending). The teeth seen are this one's.</summary>
		public ToothQuickPicture MixWith(ToothQuickPicture other) {
			if(other._scene.Size!=_scene.Size) {
				return this;
			}
			ToothQuickPicture picture=new ToothQuickPicture(_scene,_arrayPixels,_arrayItems);
			picture._pictureMixed=other;
			return picture;
		}

		private static string GetToothShown(ToothSceneItem3D item) {
			if(item.ToothId=="implant") {
				return item.Source.StartsWith(ToothSceneBuilder.SourceImplant,StringComparison.Ordinal) ? item.Source.Substring(ToothSceneBuilder.SourceImplant.Length) : "";
			}
			if(item.ToothId==ToothSceneShapes.Box) {
				return item.Source.StartsWith(ToothSceneBuilder.SourceBracket,StringComparison.Ordinal) ? item.Source.Substring(ToothSceneBuilder.SourceBracket.Length).Split(' ')[0] : "";
			}
			if(item.ToothId.StartsWith(ToothGraphic.PREFIX_TONGUE_SIDE,StringComparison.Ordinal)) {
				return item.ToothId.Substring(ToothGraphic.PREFIX_TONGUE_SIDE.Length);
			}
			return item.ToothId;
		}

		///<summary>The picture, with the lines, signs and numbers over the teeth.</summary>
		public Bitmap ToBitmap() {
			Bitmap bitmap=new Bitmap(_scene.Size.Width,_scene.Size.Height,PixelFormat.Format32bppPArgb);
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(Point.Empty,_scene.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
			try {
				Marshal.Copy(_arrayPixels,0,bitmapData.Scan0,_arrayPixels.Length);
			}
			finally {
				bitmap.UnlockBits(bitmapData);
			}
			using(Graphics g=Graphics.FromImage(bitmap))
			using(TextPainter textPainter=new TextPainter()) {
				g.TextRenderingHint=TextRenderingHint.AntiAlias;
				g.SmoothingMode=SmoothingMode.AntiAlias;
				g.PixelOffsetMode=PixelOffsetMode.Half;//the points are pixels' corners, as WPF has them
				foreach(ToothSceneItem2D item in _scene.Items2D) {
					if(item.Kind==ChartItem2DKind.Text) {
						textPainter.Draw(g,item);
						continue;
					}
					using(SolidBrush solidBrush=new SolidBrush(item.Color))
					using(GraphicsPath graphicsPath=new GraphicsPath(FillMode.Winding)) {
						foreach(PointF[] arrayPoints in item.Polygons) {
							graphicsPath.AddPolygon(arrayPoints);
						}
						g.FillPath(solidBrush,graphicsPath);
					}
				}
				if(_pictureMixed!=null) {
					using(Bitmap bitmapMixed=_pictureMixed.ToBitmap())
					using(ImageAttributes imageAttributes=new ImageAttributes()) {
						imageAttributes.SetColorMatrix(new ColorMatrix { Matrix33=0.5f });
						g.DrawImage(bitmapMixed,new Rectangle(Point.Empty,bitmap.Size),0,0,bitmap.Width,bitmap.Height,GraphicsUnit.Pixel,imageAttributes);
					}
				}
			}
			return bitmap;
		}

		///<summary>The texts of one picture, each font made once.</summary>
		private sealed class TextPainter:IDisposable {
			private readonly Dictionary<string,Font> _dictFonts=new Dictionary<string,Font>();
			private readonly StringFormat _stringFormat=new StringFormat(StringFormat.GenericTypographic);

			public void Draw(Graphics g,ToothSceneItem2D item) {
				Font font;
				if(!_dictFonts.TryGetValue(item.Font.ToString(),out font)) {
					font=new Font(item.Font.FaceName,Math.Max(1,item.Font.EmHeight),item.Font.Weight>=600 ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
					_dictFonts[item.Font.ToString()]=font;
				}
				float ascent=font.Size*font.FontFamily.GetCellAscent(font.Style)/font.FontFamily.GetEmHeight(font.Style);
				using(SolidBrush solidBrush=new SolidBrush(item.Color)) {
					g.DrawString(item.Text,font,solidBrush,item.Origin.X,item.Origin.Y+item.Font.Ascent-ascent,_stringFormat);//on the line on which the chart's own picture writes
				}
			}

			public void Dispose() {
				foreach(Font font in _dictFonts.Values) {
					font.Dispose();
				}
				_stringFormat.Dispose();
			}
		}
	}
}
