using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;

namespace SparksToothChart {
	///<summary>A tooth graphic holds all the data for one tooth to be drawn.</summary>
	public class ToothGraphic {
		private string toothID;
		public List<VertexNormal> VertexNormals;
		///<summary>Collection of type ToothGroup.</summary>
		public List<ToothGroup> Groups;
		private bool visible;
		private static float[] DefaultOrthographicXpos;
		///<summary>The rotation about the Y axis in degrees. Performed before any other rotation or translation.  Positive numbers are clockwise as viewed from occlusal.</summary>
		public float Rotate;
		///<summary>Rotation to the buccal or lingual about the X axis in degrees.  Positive numbers are to buccal. Happens 2nd, after rotateY.  Not common. Usually 0.</summary>
		public float TipB;
		///<summary>Rotation about the Z axis in degrees.  Aka tipping.  Positive numbers are mesial.  Happens last after all other rotations.</summary>
		public float TipM;
		///<summary>Shifting mesially or distally in millimeters.  Mesial is always positive, distal is negative.  Happens after all three rotations.</summary>
		public float ShiftM;
		///<summary>Shifting vertically in millimeters.  Aka supereruption.  Happens after all three rotations.  A positive number is super eruption, whether on the maxillary or mandibular.</summary>
		public float ShiftO;
		///<summary>Shifting buccolingually in millimeters.  Rare.  Usually 0.</summary>
		public float ShiftB;
		///<summary>This gets set to true if this tooth has an RCT.  The purpose of this flag is to cause the root to be painted transparently on top of the RCT.</summary>
		public bool IsRCT;
		///<summary>Set true to hide the number of the tooth from displaying.  Visible should also be set to false in this case.</summary>
		private bool hideNumber;
		///<summary>The X indicates that an extraction is planned.</summary>
		public bool DrawBigX;
		///<summary>If a big X is to be drawn, this will contain the color.</summary>
		public Color colorX;
		///<summary>If RCT, then this will contain the color.</summary>
		public Color colorRCT;
		///<summary>True if this tooth is set to show the primary letter in addition to the perm number.  This can only be true for 20 of the 32 perm teeth.  A primary tooth would never have this value set.  </summary>
		public bool ShowPrimaryLetter;
		//<summary>This gets set to true if tooth has a BU or a post.</summary>//no more.  Just set group visibility.
		//public bool IsBU;
		//<summary>If BU, then this will contain the color.</summary>//no more. Just use group color
		//public Color colorBU;
		///<summary>This gets set to true if tooth has an implant.</summary>
		public bool IsImplant;
		///<summary>If implant, then this will contain the color.</summary>
		public Color colorImplant;
		///<summary>This will be true if the tooth is a crown or retainer.  The reason it's needed is so that crowns will show on missing teeth with implants.</summary>
		public bool IsCrown;
		///<summary>True if the tooth is a bridge pontic, or a tooth on a denture or RPD.  This makes the crown visible from the F view, but not the occlusal.  It also makes the root invisible.</summary>
		public bool IsPontic;
		///<summary>This gets set to true if tooth has a sealant.</summary>
		public bool IsSealant;
		///<summary>If sealant, then this will contain the color.</summary>
		public Color colorSealant;
		///<summary>This gets set to true if tooth has a watch on it.</summary>
		public bool Watch;
		public Color colorWatch=Color.Red;
		///<summary>Paint type Text with text other than "W" (O-22, TC-5): the text drawn beyond the root tip, in the watch mark's band, or "" for
		///none. "W" is the watch mark (Watch) instead.</summary>
		public string PaintText="";
		///<summary>The colour of PaintText.</summary>
		public Color colorPaintText;
		///<summary>For perio, 1, 2, or 3.  It's a string because we'll later allow +.  The text gets drawn directly on the front of the tooth.</summary>
		public string Mobility;
		///<summary>If a mobility is set, the is the color.</summary>
		public Color colorMobility;
		///<summary>Paint type RetainedRoot (TC-6, RR-1): only the root is drawn, in colorRetainedRoot, in both views, on a tooth that is shown. Only the
		///WPF chart draws it, as only Open Dental's DirectX 11 chart did.</summary>
		public bool IsRetainedRoot;
		public Color colorRetainedRoot;
		///<summary>Paint type SpaceMaintainer (TC-6, SM-1): a bar in colorSpaceMaintainer across this tooth's space when no tooth is drawn there. A
		///primary tooth's flag stands for its permanent tooth's space. Only the WPF chart draws it.</summary>
		public bool IsSpaceMaintainer;
		public Color colorSpaceMaintainer;
		///<summary>An orthodontic bracket on the tooth's facial surface (TC-6, ORTHO-2), in colorBracket. Only the WPF chart draws it.</summary>
		public bool HasBracket;
		public Color colorBracket;

		///<summary>Shallow copy. The model holds no graphics device objects (the WPF chart builds its meshes from it in ToothMeshCache), so a copy can
		///be drawn by any chart.</summary>
		public ToothGraphic Copy() {
			//We do not need a deep copy of VertexNormals, because the list is meant for read-only purposes.
			//We do not need a deep copy of Groups, because the list is meant for read-only purposes.
			//We do not need a deep copy of DefaultOrthoXpos, because the array is meant for read-only purposes.
			return (ToothGraphic)this.MemberwiseClone();
		}

		///<summary>Used in Clone()</summary>
		internal ToothGraphic() {
			
		}

		///<summary>Called from ToothChartWrapper.ResetTeeth and the WPF chart's ToothMeshCache.  Constructor requires passing in the toothID.  Exception will be thrown if not one of the following: 1-32 or A-T.  Always loads graphics data from local resources even if in simplemode.</summary>
		public ToothGraphic(string tooth_id) {
			if(tooth_id!="implant" && !IsValidToothID(tooth_id)) {
				///<summary>This will only happen if bugs in program</summary>
				throw new ApplicationException("Invalid tooth ID");
			}
			toothID=tooth_id;
			VertexNormals=new List<VertexNormal>();
			ImportObj();
			CarveLingualClassV(1);
			SetDefaultColors();
		}

		///<summary>VIEW-DRAG: before a tooth's ID, its model for the front row seen from the tongue side.</summary>
		public const string PREFIX_TONGUE_SIDE="tongue ";
		///<summary>VIEW-DRAG: the part of its height that the lingual Class V band has there. It is as high as it is to be seen past the crown's widest part from the usual side; seen from the tongue, where nothing hides it, it
		///would cover most of an upper tooth, and look larger than L.</summary>
		private const float TONGUE_SIDE_CLASS_V=0.5f;

		///<summary>The model that a scene's item names (ToothSceneItem3D.ToothId): a tooth's, or a tooth's for the tongue side. Its groups are the same kinds, not at the same places (GetIndexOfSameGroup).</summary>
		public static ToothGraphic CreateModel(string modelName) {
			if(!modelName.StartsWith(PREFIX_TONGUE_SIDE,StringComparison.Ordinal)) {
				return new ToothGraphic(modelName);
			}
			ToothGraphic toothGraphic=new ToothGraphic { toothID=modelName.Substring(PREFIX_TONGUE_SIDE.Length),VertexNormals=new List<VertexNormal>() };
			toothGraphic.ImportObj();
			toothGraphic.CarveLingualClassV(TONGUE_SIDE_CLASS_V);
			toothGraphic.SetDefaultColors();
			return toothGraphic;
		}

		///<summary>Where the group of another model of the same tooth is in this one: the same kind, and among several of it the same one. -1 when this model has none.</summary>
		public int GetIndexOfSameGroup(ToothGraphic toothGraphicOther,int indexOther) {
			int countBefore=0;
			for(int g=0;g<indexOther;g++) {
				countBefore+=toothGraphicOther.Groups[g].GroupType==toothGraphicOther.Groups[indexOther].GroupType ? 1 : 0;
			}
			for(int g=0;g<Groups.Count;g++) {
				if(Groups[g].GroupType==toothGraphicOther.Groups[indexOther].GroupType && countBefore--==0) {
					return g;
				}
			}
			return -1;
		}

		///<summary>LINGUAL-V: how far the lingual Class V band reaches from the gum line toward the chewing surface, in mm, by the model (GetModelID). V, its mirror on the facial side, is about 1.7 mm high, but an
		///upper back tooth is widest on the lingual side just there, and hid a band of that height from the occlusal view. So each band ends where up to 2 mm of it are seen from above (about 1 mm on small teeth).
		///LingualClassVModelTests holds what is seen.</summary>
		private static readonly Dictionary<string,float> _dictLingualClassVHeights=new Dictionary<string,float> {
			{ "1",4.7f },{ "2",5.2f },{ "3",5.6f },{ "4",6.0f },{ "5",6.0f },{ "6",4.6f },{ "7",3.6f },{ "8",4.1f },
			{ "25",3.8f },{ "27",4.5f },{ "28",4.2f },{ "29",5.0f },{ "30",4.6f },{ "31",4.4f },{ "32",4.2f },
			{ "A",4.4f },{ "B",4.1f },{ "C",3.5f },{ "D",2.4f },{ "E",2.6f },{ "P",2.1f },{ "R",2.5f },{ "S",3.9f },{ "T",3.6f },
		};
		///<summary>LINGUAL-V: the band's width as part of the crown's.</summary>
		private const double LINGUAL_CLASS_V_WIDTH=0.72;
		///<summary>LINGUAL-V: how far behind the middle of the tooth it begins, in mm, so that nothing of it comes round a narrow neck into the facial view.</summary>
		private const double LINGUAL_CLASS_V_DEPTH=0.4;

		///<summary>L-BAR: how far L reaches on a lower premolar, in mm from the gum line, and its width as part of the crown's (ReshapeLowerPremolarL).</summary>
		private const double LOWER_PREMOLAR_L_HEIGHT=7.6;
		private const double LOWER_PREMOLAR_L_WIDTH=0.42;
		///<summary>L-BAR: how far behind the middle of the tooth it begins, in mm: on the lingual cusp, not in the groove before it.</summary>
		private const double LOWER_PREMOLAR_L_DEPTH=1.5;

		///<summary>The number of VertexNormals of the model itself. Those after them lie on the edges of the lingual Class V band (CarveLingualClassV).</summary>
		public int CountVertexNormalsModel { get; private set; }

		///<summary>The tooth on the right side whose model this tooth has (ImportObj); 25 for the four lower incisors, P for the primary ones.</summary>
		private static string GetModelID(string tooth_id) {
			if(Tooth.IsPrimary(tooth_id)) {
				char letter=tooth_id[0];
				if(letter>='F' && letter<='J') {
					letter=(char)('A'+('J'-letter));
				}
				else if(letter>='K' && letter<='O') {
					letter=(char)('T'-(letter-'K'));
				}
				return letter=='Q' ? "P" : letter.ToString();
			}
			int number=IdToInt(tooth_id);
			if(number>=9 && number<=16) {
				number=17-number;
			}
			else if(number>=17 && number<=24) {
				number=49-number;
			}
			return (number==26 ? 25 : number).ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Whether the tooth is its model mirrored in X: teeth 9 to 24 and the primary teeth over them.</summary>
		private bool IsModelMirrored() {
			return toothID!="implant" && IdToInt(toothID)>=9 && IdToInt(toothID)<=24;
		}

		///<summary>Makes the lingual Class V band (LINGUAL-V), which the tooth models do not have: what faces away from the tooth's V, from the gum line up to the height above, over the middle of the crown. The
		///faces are cut at its edges. What is cut from the enamel is the group LV; what is cut from L, and on front teeth and the lower first premolars from M and D, goes into groups of their own (LLV, MLV, DLV), which L, M and D
		///paint as before and L5 paints too. Every tooth gets LV, empty when it has no V band. Appended after the model's groups, so their places do not change.</summary>
		private void CarveLingualClassV(float partOfHeight) {
			ToothGroup groupLingualClassV=new ToothGroup();
			groupLingualClassV.GroupType=ToothGroupType.LV;
			int countGroupsModel=Groups.Count;
			CountVertexNormalsModel=VertexNormals.Count;
			Groups.Add(groupLingualClassV);
			ToothGroup groupV=GetGroup(ToothGroupType.V);
			float height;
			if(groupV==null || toothID=="implant" || !_dictLingualClassVHeights.TryGetValue(GetModelID(toothID),out height)) {
				return;
			}
			height*=partOfHeight;
			double xFacial=0;
			double zFacial=0;
			foreach(Face face in groupV.Faces) {
				foreach(int index in face.IndexList) {
					xFacial+=VertexNormals[index].Normal.X;
					zFacial+=VertexNormals[index].Normal.Z;
				}
			}
			double lengthFacial=Math.Sqrt(xFacial*xFacial+zFacial*zFacial);
			if(lengthFacial==0) {
				return;
			}
			xFacial/=lengthFacial;
			zFacial/=lengthFacial;
			//Across the crown, from one side to the other as seen from V, in the same order on a mirrored tooth, so that its faces stay those of its model.
			double signAcross=IsModelMirrored() ? -1 : 1;
			double GetAcross(Vertex3f vertex) {
				return signAcross*(vertex.X*zFacial-vertex.Z*xFacial);
			}
			double acrossMin=double.MaxValue;
			double acrossMax=double.MinValue;
			foreach(ToothGroupType groupType in new[] { ToothGroupType.Enamel,ToothGroupType.L,ToothGroupType.M,ToothGroupType.D }) {
				foreach(Face face in GetGroup(groupType)?.Faces??new List<Face>()) {
					foreach(int index in face.IndexList) {
						double across=GetAcross(VertexNormals[index].Vertex);
						acrossMin=Math.Min(acrossMin,across);
						acrossMax=Math.Max(acrossMax,across);
					}
				}
			}
			double acrossMiddle=(acrossMin+acrossMax)/2;
			double acrossHalf=(acrossMax-acrossMin)/2*LINGUAL_CLASS_V_WIDTH;
			int signUp=IsMaxillary(toothID) ? -1 : 1;//toward the chewing surface
			string modelID=GetModelID(toothID);
			if(modelID=="28" || modelID=="29") {
				double acrossHalfL=(acrossMax-acrossMin)/2*LOWER_PREMOLAR_L_WIDTH;
				ReshapeLowerPremolarL(new Func<Vertex3f,double>[] {
					vertex => LOWER_PREMOLAR_L_HEIGHT-signUp*(double)vertex.Y,
					vertex => acrossHalfL-(GetAcross(vertex)-acrossMiddle),
					vertex => acrossHalfL+(GetAcross(vertex)-acrossMiddle),
					vertex => -LOWER_PREMOLAR_L_DEPTH-(vertex.X*xFacial+vertex.Z*zFacial),
				},xFacial,zFacial);
			}
			Func<Vertex3f,double>[] arrayEdges={
				vertex => height-signUp*(double)vertex.Y,
				vertex => acrossHalf-(GetAcross(vertex)-acrossMiddle),
				vertex => acrossHalf+(GetAcross(vertex)-acrossMiddle),
				vertex => -LINGUAL_CLASS_V_DEPTH-(vertex.X*xFacial+vertex.Z*zFacial),
			};
			bool hasBandOnSides=IsAnterior(toothID) || modelID=="28";//where M and D come round to the lingual side
			for(int g=0;g<countGroupsModel;g++) {
				ToothGroup groupPart=null;
				switch(Groups[g].GroupType) {
					case ToothGroupType.Enamel:
						groupPart=groupLingualClassV;
						break;
					case ToothGroupType.L:
						groupPart=new ToothGroup { GroupType=ToothGroupType.LLV };
						break;
					case ToothGroupType.M:
						groupPart=hasBandOnSides ? new ToothGroup { GroupType=ToothGroupType.MLV } : null;
						break;
					case ToothGroupType.D:
						groupPart=hasBandOnSides ? new ToothGroup { GroupType=ToothGroupType.DLV } : null;
						break;
				}
				if(groupPart==null) {
					continue;
				}
				List<Face> listFacesKept=new List<Face>();
				foreach(Face face in Groups[g].Faces) {
					if(IsFacingAway(face,xFacial,zFacial)) {
						CutFace(face,arrayEdges,groupPart.Faces,listFacesKept);
					}
					else {
						listFacesKept.Add(face);
					}
				}
				Groups[g].Faces=listFacesKept;
				if(groupPart!=groupLingualClassV && groupPart.Faces.Count>0) {
					Groups.Add(groupPart);
				}
			}
		}

		///<summary>L-BAR (owner, 2026-12-31): on the lower premolars the models draw L as a band at the gum line, which is what the lingual Class V looks like. Here L is an upright bar up the lingual cusp, as on the
		///other back teeth; what it leaves at its sides is enamel. On purpose not as Open Dental draws these four teeth.</summary>
		private void ReshapeLowerPremolarL(Func<Vertex3f,double>[] arrayEdges,double xFacial,double zFacial) {
			ToothGroup groupL=GetGroup(ToothGroupType.L);
			ToothGroup groupEnamel=GetGroup(ToothGroupType.Enamel);
			List<Face> listFacesL=new List<Face>();
			List<Face> listFacesEnamel=new List<Face>();
			foreach(Face face in groupEnamel.Faces.Concat(groupL.Faces)) {
				if(IsFacingAway(face,xFacial,zFacial)) {
					CutFace(face,arrayEdges,listFacesL,listFacesEnamel);
				}
				else {
					listFacesEnamel.Add(face);
				}
			}
			groupL.Faces=listFacesL;
			groupEnamel.Faces=listFacesEnamel;
		}

		///<summary>Whether the face is on the lingual half of the tooth (not on the slope of a facial cusp) and its normal, across the tooth, points more than about 99 degrees from the facial side. On a front tooth
		///also the walls of the grooves, which point sideways.</summary>
		private bool IsFacingAway(Face face,double xFacial,double zFacial) {
			double sum=0;
			double length=0;
			double depth=0;
			foreach(int index in face.IndexList) {
				Vertex3f normal=VertexNormals[index].Normal;
				depth+=VertexNormals[index].Vertex.X*xFacial+VertexNormals[index].Vertex.Z*zFacial;
				sum+=normal.X*xFacial+normal.Z*zFacial;
				length+=Math.Sqrt(normal.X*(double)normal.X+normal.Z*(double)normal.Z);
			}
			return length>0 && depth<0 && sum/length<(IsAnterior(toothID) ? 0 : -0.15);
		}

		///<summary>Cuts the face along the edges, each positive on its inner side: what lies inside all of them goes into listFacesInside, the rest into listFacesOutside. A face that no edge crosses is not
		///changed.</summary>
		private void CutFace(Face face,Func<Vertex3f,double>[] arrayEdges,List<Face> listFacesInside,List<Face> listFacesOutside) {
			if(Array.TrueForAll(arrayEdges,edge => face.IndexList.TrueForAll(x => edge(VertexNormals[x].Vertex)>=0))) {
				listFacesInside.Add(face);
				return;
			}
			if(Array.Exists(arrayEdges,edge => face.IndexList.TrueForAll(x => edge(VertexNormals[x].Vertex)<=0))) {
				listFacesOutside.Add(face);
				return;
			}
			List<int> listInside=face.IndexList;
			foreach(Func<Vertex3f,double> edge in arrayEdges) {
				List<int> listNext=new List<int>();
				List<int> listOutside=new List<int>();
				for(int i=0;i<listInside.Count;i++) {
					int index=listInside[i];
					int indexNext=listInside[(i+1)%listInside.Count];
					double distance=edge(VertexNormals[index].Vertex);
					double distanceNext=edge(VertexNormals[indexNext].Vertex);
					if(distance>=0) {
						listNext.Add(index);
					}
					if(distance<=0) {
						listOutside.Add(index);
					}
					if((distance>0 && distanceNext<0) || (distance<0 && distanceNext>0)) {
						float part=(float)(distance/(distance-distanceNext));
						VertexNormal vertexNormal=new VertexNormal();
						vertexNormal.Vertex=GetBetween(VertexNormals[index].Vertex,VertexNormals[indexNext].Vertex,part);
						vertexNormal.Normal=GetBetween(VertexNormals[index].Normal,VertexNormals[indexNext].Normal,part);
						VertexNormals.Add(vertexNormal);
						listNext.Add(VertexNormals.Count-1);
						listOutside.Add(VertexNormals.Count-1);
					}
				}
				if(listOutside.Count>2) {
					listFacesOutside.Add(new Face { IndexList=listOutside });
				}
				listInside=listNext;
				if(listInside.Count<3) {
					return;
				}
			}
			listFacesInside.Add(new Face { IndexList=listInside });
		}

		private static Vertex3f GetBetween(Vertex3f vertexFrom,Vertex3f vertexTo,float part) {
			return new Vertex3f(vertexFrom.X+(vertexTo.X-vertexFrom.X)*part,vertexFrom.Y+(vertexTo.Y-vertexFrom.Y)*part,vertexFrom.Z+(vertexTo.Z-vertexFrom.Z)*part);
		}

		public override string ToString() {
			string retVal=this.toothID;
			if(IsRCT) {
				retVal+=", RCT";
			}
			return retVal;
		}

		#region properties

		///<summary>ToothID is set when creating a tooth object. It can never be changed.  Valid values are 1-32 or A-T.</summary>
		public string ToothID {
			get {
				return toothID;
			}
			set {
				//
			}
		}

		///<summary>Set false if teeth are missing.  All primary teeth initially set to false.</summary>
		public bool Visible {
			get {
				return visible;
			}
			set {
				visible=value;
			}
		}

		///<summary>Set true to hide the number of the tooth from displaying.  Visible should also be set to false in this case.</summary>
		public bool HideNumber {
			get {
				return hideNumber;
			}
			set {
				hideNumber=value;
			}
		}

		#endregion properties

		#region Public Methods

		///<summary>Resets this tooth graphic to original location, visiblity, and no restorations.  If primary tooth, then Visible=false.  </summary>
		public void Reset() {
			if(Tooth.IsPrimary(ToothID)) {
				visible=false;
			}
			else {
				visible=true;
			}
			TipM=0;
			TipB=0;
			Rotate=0;
			ShiftB=0;
			ShiftM=0;
			ShiftO=0;
			SetDefaultColors();
			IsRCT=false;
			hideNumber=false;
			DrawBigX=false;
			ShowPrimaryLetter=false;
			//IsBU=false;
			IsImplant=false;
			IsCrown=false;
			IsPontic=false;
			IsSealant=false;
			Watch=false;
			PaintText="";
			IsRetainedRoot=false;
			IsSpaceMaintainer=false;
			HasBracket=false;
		}

		public void SetSurfaceColors(string surfaces,Color color){
			for(int i=0;i<surfaces.Length;i++){
				if(surfaces[i]=='M'){
					SetGroupColor(ToothGroupType.M,color);
					SetGroupColor(ToothGroupType.MLV,color);
					SetGroupColor(ToothGroupType.MF,color);
				}
				else if(surfaces[i]=='O') {
					SetGroupColor(ToothGroupType.O,color);
				}
				else if(surfaces[i]=='D') {
					SetGroupColor(ToothGroupType.D,color);
					SetGroupColor(ToothGroupType.DLV,color);
					SetGroupColor(ToothGroupType.DF,color);
				}
				else if(surfaces[i]=='B') {
					SetGroupColor(ToothGroupType.B,color);
				}
				else if(surfaces[i]=='L' && i+1<surfaces.Length && surfaces[i+1]=='5') {//L5, the lingual Class V (LINGUAL-V; Tooth.SurfMarkLingualClassV)
					SetGroupColor(ToothGroupType.LV,color);
					SetGroupColor(ToothGroupType.LLV,color);
					SetGroupColor(ToothGroupType.MLV,color);
					SetGroupColor(ToothGroupType.DLV,color);
					i++;
				}
				else if(surfaces[i]=='L') {
					SetGroupColor(ToothGroupType.L,color);
					SetGroupColor(ToothGroupType.LLV,color);
				}
				else if(surfaces[i]=='V') {
					SetGroupColor(ToothGroupType.V,color);
				}
				else if(surfaces[i]=='I') {
					SetGroupColor(ToothGroupType.I,color);
					SetGroupColor(ToothGroupType.IF,color);
				}
				else if(surfaces[i]=='F') {
					SetGroupColor(ToothGroupType.F,color);
				}
			}
		}

		///<summary>Used to set enamel, cementum, and BU colors externally. The enamel includes the lingual Class V band carved from it (LINGUAL-V),
		///so a crown or pontic has no unpainted band.</summary>
		public void SetGroupColor(ToothGroupType groupType,Color paintColor){
			for(int i=0;i<Groups.Count;i++){
				if(Groups[i].GroupType!=groupType && !(groupType==ToothGroupType.Enamel && Groups[i].GroupType==ToothGroupType.LV)){
					continue;
				}
				Groups[i].PaintColor=paintColor;
			}
			//if type not found, then no action is taken
		}

		///<summary>Used in constructor and also in Reset.  Also sets visibility of all groups to true except RCT visible false.</summary>
		private void SetDefaultColors(){
			for(int i=0;i<Groups.Count;i++){
				if(Groups[i].GroupType==ToothGroupType.Cementum) {
					Groups[i].PaintColor=Color.FromArgb(255,250,245,223);//255,250,230);
				}
				else {//enamel
					Groups[i].PaintColor=Color.FromArgb(255,250,250,240);//255,255,245);
				}
				if(Groups[i].GroupType==ToothGroupType.Canals
					|| Groups[i].GroupType==ToothGroupType.Buildup)
				{
					Groups[i].Visible=false;
				}
				else{
					Groups[i].Visible=true;
				}
			}
		}

		///<summary>Used to set the root invisible.</summary>
		public void SetGroupVisibility(ToothGroupType groupType,bool setVisible) {
			for(int i=0;i<Groups.Count;i++) {
				if(Groups[i].GroupType!=groupType) {
					continue;
				}
				Groups[i].Visible=setVisible;
			}
		}

		///<summary></summary>
		public ToothGroup GetGroup(ToothGroupType groupType){
			for(int i=0;i<Groups.Count;i++) {
				if(Groups[i].GroupType==groupType) {
					return Groups[i];
				}
			}
			return null;
		}

		///<summary>This is used when calling display lists.</summary>
		public int GetIndexForDisplayList(ToothGroup group) {
			int toothInt=Tooth.ToOrdinal(toothID);
			//this can be enhanced later, but it's very simple for now.
			return (toothInt*15)+(int)group.GroupType;
		}

		#endregion Public Methods

		#region static functions
		//The reason these are all here instead of just using the Tooth class is that the graphical chart does not support supernumerary teeth,
		//so these methods handle that properly.

		///<summary>Strict validator for toothID. Will not handle any international tooth nums since all internal toothID's are in US format.  True if 1-32 or A-T.  Since supernumerary not currently handled, 51-82 and AS-TS return false.  Any invalid values also return false.</summary>
		public static bool IsValidToothID(string tooth_id) {
			if(!Tooth.IsValidDB(tooth_id)) {
				return false;
			}
			if(Tooth.IsSuperNum(tooth_id)){
				return false;
			}
			return true;
		}

		///<summary>The tooth_id should be validated before coming here, but it won't crash if invalid.  Primary or perm are ok.  Empty and null are also ok.  Result is always 1-32 or -1 if invalid tooth_id.  Supernumerary not allowed</summary>
		public static int IdToInt(string tooth_id) {
			if(!IsValidToothID(tooth_id)) {
				return -1;
			}
			return Tooth.ToInt(tooth_id);
		}

		///<summary>The actual specific width of the tooth in mm.  Used to lay out the teeth on the screen.  Value taken from Wheelers Dental Anatomy.  Used in the orthographic projection.  Also used when building the teeth in the first place.  The perspective projection will need to adjust these numbers because of the curvature of the arch.  Only the widths of permanent teeth are used for layout.  If a primary tooth is passed in, it will give an error.</summary>
		public static float GetWidth(string tooth_id) {
			switch(tooth_id) {
				case "1":
				case "16":
					return 8.5f;
				case "2":
				case "15":
					return 9f;
				case "3":
				case "14":
					return 10f;
				case "4":
				case "5":
				case "13":
				case "12":
					return 7f;
				case "6":
				case "11":
					return 7.5f;
				case "7":
				case "10":
					return 6.5f;
				case "8":
				case "9":
					return 8.5f;
				case "17":
				case "32":
					return 10f;
				case "18":
				case "31":
					return 10.5f;
				case "19":
				case "30":
					return 11f;
				case "20":
				case "21":
				case "29":
				case "28":
					return 7f;
				case "22":
				case "27":
					return 7f;
				case "23":
				case "26":
					return 5f;//5.5f;
				case "24":
				case "25":
					return 5f;
				default:
					throw new ApplicationException(tooth_id);
				//return 0;
			}
		}

		///<summary></summary>
		public static float GetWidth(int tooth_num) {
			return GetWidth(tooth_num.ToString());
		}

		///<summary>The x position of the center of the given tooth, with midline being 0.  Calculated once, then used to quickly calculate mouse positions and tooth positions.  All values are in mm.</summary>
		public static float GetDefaultOrthographicXpos(int intTooth) {
			if(DefaultOrthographicXpos==null) {
				DefaultOrthographicXpos=new float[33];//0-32, 0 not used
				float spacing=0;//the distance between each adjacent tooth.
				DefaultOrthographicXpos[8]=-spacing/2f-GetWidth(8)/2f;
				DefaultOrthographicXpos[7]=DefaultOrthographicXpos[8]-spacing-GetWidth(8)/2f-GetWidth(7)/2f;
				DefaultOrthographicXpos[6]=DefaultOrthographicXpos[7]-spacing-GetWidth(7)/2f-GetWidth(6)/2f;
				DefaultOrthographicXpos[5]=DefaultOrthographicXpos[6]-spacing-GetWidth(6)/2f-GetWidth(5)/2f;
				DefaultOrthographicXpos[4]=DefaultOrthographicXpos[5]-spacing-GetWidth(5)/2f-GetWidth(4)/2f;
				DefaultOrthographicXpos[3]=DefaultOrthographicXpos[4]-spacing-GetWidth(4)/2f-GetWidth(3)/2f;
				DefaultOrthographicXpos[2]=DefaultOrthographicXpos[3]-spacing-GetWidth(3)/2f-GetWidth(2)/2f;
				DefaultOrthographicXpos[1]=DefaultOrthographicXpos[2]-spacing-GetWidth(2)/2f-GetWidth(1)/2f;
				DefaultOrthographicXpos[9]=-DefaultOrthographicXpos[8];
				DefaultOrthographicXpos[10]=-DefaultOrthographicXpos[7];
				DefaultOrthographicXpos[11]=-DefaultOrthographicXpos[6];
				DefaultOrthographicXpos[12]=-DefaultOrthographicXpos[5];
				DefaultOrthographicXpos[13]=-DefaultOrthographicXpos[4];
				DefaultOrthographicXpos[14]=-DefaultOrthographicXpos[3];
				DefaultOrthographicXpos[15]=-DefaultOrthographicXpos[2];
				DefaultOrthographicXpos[16]=-DefaultOrthographicXpos[1];
				DefaultOrthographicXpos[24]=spacing/2f+GetWidth(24)/2f;
				DefaultOrthographicXpos[23]=DefaultOrthographicXpos[24]+spacing+GetWidth(24)/2f+GetWidth(23)/2f;
				DefaultOrthographicXpos[22]=DefaultOrthographicXpos[23]+spacing+GetWidth(23)/2f+GetWidth(22)/2f;
				DefaultOrthographicXpos[21]=DefaultOrthographicXpos[22]+spacing+GetWidth(22)/2f+GetWidth(21)/2f;
				DefaultOrthographicXpos[20]=DefaultOrthographicXpos[21]+spacing+GetWidth(21)/2f+GetWidth(20)/2f;
				DefaultOrthographicXpos[19]=DefaultOrthographicXpos[20]+spacing+GetWidth(20)/2f+GetWidth(19)/2f;
				DefaultOrthographicXpos[18]=DefaultOrthographicXpos[19]+spacing+GetWidth(19)/2f+GetWidth(18)/2f;
				DefaultOrthographicXpos[17]=DefaultOrthographicXpos[18]+spacing+GetWidth(18)/2f+GetWidth(17)/2f;
				DefaultOrthographicXpos[25]=-DefaultOrthographicXpos[24];
				DefaultOrthographicXpos[26]=-DefaultOrthographicXpos[23];
				DefaultOrthographicXpos[27]=-DefaultOrthographicXpos[22];
				DefaultOrthographicXpos[28]=-DefaultOrthographicXpos[21];
				DefaultOrthographicXpos[29]=-DefaultOrthographicXpos[20];
				DefaultOrthographicXpos[30]=-DefaultOrthographicXpos[19];
				DefaultOrthographicXpos[31]=-DefaultOrthographicXpos[18];
				DefaultOrthographicXpos[32]=-DefaultOrthographicXpos[17];
			}
			if(intTooth<1 || intTooth>32) {
				throw new ApplicationException("Invalid tooth_num: "+intTooth.ToString());//just for debugging
			}
			return DefaultOrthographicXpos[intTooth];
		}

		///<summary></summary>
		public static bool IsMaxillary(string tooth_id) {
			if(!IsValidToothID(tooth_id)) {
				return false;
			}
			return Tooth.IsMaxillary(tooth_id);
		}

		///<summary></summary>
		public static bool IsAnterior(string tooth_id) {
			if(!IsValidToothID(tooth_id)) {
				return false;
			}
			return Tooth.IsAnterior(tooth_id);
		}

		///<summary>True if on the right side of the mouth.</summary>
		public static bool IsRight(string tooth_id) {
			if(!IsValidToothID(tooth_id)) {
				return false;
			}
			int intTooth=IdToInt(tooth_id);
			if(intTooth>=1 && intTooth<=8) {
				return true;
			}
			if(intTooth>=25 && intTooth<=32) {
				return true;
			}
			return false;
		}

		#endregion static functions

		///<summary>Should only be run on startup for efficiency.</summary>
		private void ImportObj() {
			byte[] buffer=null;
			if(toothID=="1" || toothID=="16") {
				buffer=Properties.Resources.tooth1;
			}
			else if(toothID=="2" || toothID=="15") {
				buffer=Properties.Resources.tooth2;
			}
			else if(toothID=="3" || toothID=="14") {
				//file+="3.obj";
				buffer=Properties.Resources.tooth3;
			}
			else if(toothID=="4" || toothID=="13") {
				buffer=Properties.Resources.tooth4;
			}
			else if(toothID=="5" || toothID=="12") {
				buffer=Properties.Resources.tooth5;
			}
			else if(toothID=="6" || toothID=="11") {
				buffer=Properties.Resources.tooth6;
			}
			else if(toothID=="7" ||toothID=="10") {
				buffer=Properties.Resources.tooth7;
			}
			else if(toothID=="8" || toothID=="9") {
				buffer=Properties.Resources.tooth8;
			}
			else if(toothID=="17" || toothID=="32") {
				buffer=Properties.Resources.tooth32;
			}
			else if(toothID=="18" || toothID=="31") {
				buffer=Properties.Resources.tooth31;
			}
			else if(toothID=="19" || toothID=="30") {
				buffer=Properties.Resources.tooth30;
			}
			else if(toothID=="20" || toothID=="29") {
				buffer=Properties.Resources.tooth29;
			}
			else if(toothID=="21" || toothID=="28") {
				buffer=Properties.Resources.tooth28;
			}
			else if(toothID=="22" || toothID=="27") {
				buffer=Properties.Resources.tooth27;
			}
			else if(toothID=="23" || toothID=="24" || toothID=="25" ||toothID=="26") {
				buffer=Properties.Resources.tooth25;
			}
			else if(toothID=="A" || toothID=="J") {
				buffer=Properties.Resources.toothA;
			}
			else if(toothID=="B" || toothID=="I") {
				buffer=Properties.Resources.toothB;
			}
			else if(toothID=="C" || toothID=="H") {
				buffer=Properties.Resources.toothC;
			}
			else if(toothID=="D" || toothID=="G") {
				buffer=Properties.Resources.toothD;
			}
			else if(toothID=="E" || toothID=="F") {
				buffer=Properties.Resources.toothE;
			}
			else if(toothID=="P" || toothID=="O" || toothID=="Q" || toothID=="N") {
				buffer=Properties.Resources.toothP;
			}
			else if(toothID=="R" || toothID=="M") {
				buffer=Properties.Resources.toothR;
			}
			else if(toothID=="S" || toothID=="L") {
				buffer=Properties.Resources.toothS;
			}
			else if(toothID=="T" || toothID=="K") {
				buffer=Properties.Resources.toothT;
			}
			else if(toothID=="implant"){
				buffer=Properties.Resources.implant;
			}
			bool flipHorizontally=IsModelMirrored();
			//There will not necessarily be the same number of vertices as normals.
			//But as they get paired up later, we will create a 1:1 relationship.
			List<Vertex3f> verts=new List<Vertex3f>();
			List<Vertex3f> norms=new List<Vertex3f>();
			Groups=new List<ToothGroup>();
			//ArrayList ALf=new ArrayList();//faces always part of a group
			List<Face> faces=new List<Face>();
			MemoryStream stream=new MemoryStream(buffer);
			using(StreamReader sr = new StreamReader(stream)){
				String line;
				Vertex3f vertex;
				string[] items;
				string[] subitems;
				Face face;
				ToothGroup group=null;
				while((line = sr.ReadLine()) != null) {
					if(line.StartsWith("#")//comment
						|| line.StartsWith("mtllib")//material library.  We build our own.
						|| line.StartsWith("usemtl")//use material
						|| line.StartsWith("o")) {//object. There's only one object 
						continue;
					}
					if(line.StartsWith("v ")) {//vertex
						items=line.Split(new char[] { ' ' });
						vertex=new Vertex3f();//float[3];
						if(flipHorizontally) {
							vertex.X=-Convert.ToSingle(items[1],CultureInfo.InvariantCulture);
						}
						else {
							vertex.X=Convert.ToSingle(items[1],CultureInfo.InvariantCulture);
						}
						vertex.Y=Convert.ToSingle(items[2],CultureInfo.InvariantCulture);
						vertex.Z=Convert.ToSingle(items[3],CultureInfo.InvariantCulture);
						verts.Add(vertex);
						continue;
					}
					if(line.StartsWith("vn")) {//vertex normal
						items=line.Split(new char[] { ' ' });
						vertex=new Vertex3f();//new float[3];
						if(flipHorizontally) {
							vertex.X=-Convert.ToSingle(items[1],CultureInfo.InvariantCulture);
						}
						else {
							vertex.X=Convert.ToSingle(items[1],CultureInfo.InvariantCulture);
						}
						vertex.Y=Convert.ToSingle(items[2],CultureInfo.InvariantCulture);
						vertex.Z=Convert.ToSingle(items[3],CultureInfo.InvariantCulture);
						norms.Add(vertex);
						continue;
					}
					if(line.StartsWith("g")) {//group
						if(group != null) {
							//move all faces into the existing group
							group.Faces=new List<Face>(faces);
							//move the existing group into the AL
							Groups.Add(group);
						}
						//start a new group to which all subsequent faces will be attached.
						group=new ToothGroup();
						faces=new List<Face>();
						//group.PaintColor=Color.FromArgb(255,255,253,209);//default to enamel
						switch(line) {
							default:
								group.GroupType=ToothGroupType.None;
								break;
							case "g cube1_Cementum":
								group.GroupType=ToothGroupType.Cementum;
								break;
							case "g cube1_Enamel2":
								group.GroupType=ToothGroupType.Enamel;
								break;
							case "g cube1_M":
								group.GroupType=ToothGroupType.M;
								break;
							case "g cube1_D":
								group.GroupType=ToothGroupType.D;
								break;
							case "g cube1_F":
								group.GroupType=ToothGroupType.F;
								break;
							case "g cube1_I":
								group.GroupType=ToothGroupType.I;
								break;
							case "g cube1_L":
								group.GroupType=ToothGroupType.L;
								break;
							case "g cube1_V":
								group.GroupType=ToothGroupType.V;
								break;
							case "g cube1_B":
								group.GroupType=ToothGroupType.B;
								break;
							case "g cube1_O":
								group.GroupType=ToothGroupType.O;
								break;
							case "g cube1_Canals":
								group.GroupType=ToothGroupType.Canals;
								break;
							case "g cube1_Buildup":
								group.GroupType=ToothGroupType.Buildup;
								break;
							case "g cube1_Implant":
								group.GroupType=ToothGroupType.Implant;
								break;
							case "g cube1_EnamelF":
								group.GroupType=ToothGroupType.EnamelF;
								break;
							case "g cube1_DF":
								group.GroupType=ToothGroupType.DF;
								break;
							case "g cube1_MF":
								group.GroupType=ToothGroupType.MF;
								break;
							case "g cube1_IF":
								group.GroupType=ToothGroupType.IF;
								break;
						}
					}
					if(line.StartsWith("f")) {//face. Usually 4 vertices, but not always.
						items=line.Split(new char[] { ' ' });
						face=new Face();
						VertexNormal vertnorm;
						int vertIdx;
						int normIdx;
						//do we need to load these backwards for flipping, so they'll still be counterclockwise?
						//It seems to work anyway, but it's something to keep in mind for later.
						for(int i=1;i<items.Length;i++){//face.GetLength(0);i++) {
							subitems=items[i].Split(new char[] { '/' });// eg: 9//9  this is an index to a given vertex/normal.
							vertnorm=new VertexNormal();//unlike the old way of just storing idxs, we will actually store vertices.
							vertIdx=Convert.ToInt32(subitems[0])-1;
							normIdx=Convert.ToInt32(subitems[2])-1;
							vertnorm.Vertex=verts[vertIdx];
							vertnorm.Normal=norms[normIdx];
							face.IndexList.Add(GetIndexForVertNorm(vertnorm));
						}
						faces.Add(face);
						continue;
					}
				}//while readline
				//For the very last group, move all faces into the group
				group.Faces=new List<Face>(faces);//new int[ALf.Count][][];
				//move the last group into the AL
				Groups.Add(group);
			}
			//MessageBox.Show(Vertices[2,2].ToString());
		}

		///<summary>Tries to find an existing VertexNormal in the list for this tooth.  If it can, then it returns that index.  If it can't then it adds this VertexNormal to the list and returns the last index.</summary>
		private int GetIndexForVertNorm(VertexNormal vertnorm) {
			//if(VertexNormals
			for(int i=0;i<VertexNormals.Count;i++) {
				if(VertexNormals[i].Vertex != vertnorm.Vertex) {
					continue;
				}
				if(VertexNormals[i].Normal != vertnorm.Normal) {
					continue;
				}
				return i;
			}
			//couldn't find
			VertexNormals.Add(vertnorm);
			return VertexNormals.Count-1;
		}

		///<summary>For any given tooth, there may only be one line in the returned list, or some teeth might have a few lines representing the root canals.</summary>
		public List<LineSimple> GetRctLines() {
			List<LineSimple> retVal=new List<LineSimple>();
			LineSimple line;
			#region Permanent Teeth
			#region Maxillary/Upper
			if(toothID=="1") {
				line=new LineSimple(
					-.7f,9.6f,1.6f, 
					.6f,8,1.6f ,
					1.2f,5.8f,1.6f ,
					.8f,0,.9f);
				retVal.Add(line);
				line=new LineSimple(
					-1.8f,9.5f,1.6f,
					-1.6f,8,1.6f,
					-1.6f,5.8f,1.6f,
					-.9f,0,.9f);
				retVal.Add(line);
			}
			if(toothID=="16") {
				line=new LineSimple(
					.7f,9.6f,1.6f, 
					-.6f,8,1.6f,
					-1.2f,5.8f,1.6f,
					-.8f,0,.9f);
				retVal.Add(line);
				line=new LineSimple(
					1.8f,9.5f,1.6f , 
					1.6f,8,1.6f ,
					1.6f,5.8f,1.6f ,
					.9f,0,.9f );
				retVal.Add(line);
			}
			if(toothID=="2") {
				line=new LineSimple(
					.3f,10.6f,3.4f , 
					1.4f,8,3.2f ,
					1.7f,5,1.9f ,
					.9f,0,1f);
				retVal.Add(line);
				line=new LineSimple(
					-1.8f,10.5f,3.4f , 
					-2,7,3.2f ,
					-1.7f,4,1.9f ,
					-1,0,1.1f );
				retVal.Add(line);
				line=new LineSimple(
					-2,11.5f,-3.7f , 
					-.6f,6.3f,-4 ,
					0,0,-2.3f);
				retVal.Add(line);
			}
			if(toothID=="15") {
				line=new LineSimple(
					-.3f,10.6f,3.4f , 
					-1.4f,8,3.2f ,
					-1.7f,5,1.9f ,
					-.9f,0,1f );
				retVal.Add(line);
				line=new LineSimple(
					1.8f,10.5f,3.4f , 
					2,7,3.2f ,
					1.7f,4,1.9f ,
					1,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					2,11.5f,-3.7f , 
					.6f,6.3f,-4 ,
					0,0,-2.3f );
				retVal.Add(line);
			}
			if(toothID=="3") {
				line=new LineSimple(
					1.4f,11.5f,3.4f , 
					2.2f,9.4f,3.2f ,
					2.4f,6.7f,3.2f ,
					1.2f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					-2.7f,11.5f,3.4f , 
					-2.9f,9,3.2f ,
					-2.6f,5,3.2f ,
					-1.2f,0,1.1f );
				retVal.Add(line);
				line=new LineSimple(
					0,12.5f,-4.3f, 
					0,9.4f,-4.3f ,
					0,0,-2.2f );
				retVal.Add(line);
			}
			if(toothID=="14") {
				line=new LineSimple(
					-1.4f,11.5f,3.4f, 
					-2.2f,9.4f,3.2f ,
					-2.4f,6.7f,3.2f ,
					-1.2f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					2.7f,11.5f,3.4f , 
					2.9f,9,3.2f ,
					2.6f,5,3.2f ,
					1.2f,0,1.1f );
				retVal.Add(line);
				line=new LineSimple(
					0,12.5f,-4.3f , 
					0,9.4f,-4.3f ,
					0,0,-2.2f );
				retVal.Add(line);
			}
			if(toothID=="4") {
				line=new LineSimple(
					0,13.5f,1.2f , 
					-.2f,10,.6f ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="13") {
				line=new LineSimple(
					0,13.5f,1.2f , 
					.2f,10,.6f ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="5") {
				line=new LineSimple(
					-1.1f,13.5f,1.6f , 
					0,6,1.6f ,
					0,0,1 );
				retVal.Add(line);
			}
			if(toothID=="12") {
				line=new LineSimple(
					1.1f,13.5f,1.6f , 
					0,6,1.6f ,
					0,0,1);
				retVal.Add(line);
			}
			if(toothID=="6") {
				line=new LineSimple(
					-.4f,16.5f,0 , 
					0,11,0 ,
					0,0,0);
				retVal.Add(line);
			}
			if(toothID=="11") {
				line=new LineSimple(
					.4f,16.5f,0 , 
					0,11,0,
					0,0,0);
				retVal.Add(line);
			}
			if(toothID=="7") {
				line=new LineSimple(
					-.8f,12.5f,.6f , 
					-.3f,10,0 ,
					0,0,0);
				retVal.Add(line);
			}
			if(toothID=="10") {
				line=new LineSimple(
					.8f,12.5f,.6f , 
					.3f,10,0 ,
					0,0,0);
				retVal.Add(line);
			}
			if(toothID=="8"){
				line=new LineSimple(
					0,12.6f,0 , 
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="9") {
				line=new LineSimple( 
					0,12.6f,0 , 
					0,0,0 );
				retVal.Add(line);
			}
			#endregion Maxillary/Upper
			#region Mandibular/Lower
			if(toothID=="25" || toothID=="26") {
				line=new LineSimple(
					-.5f,-12,0 ,
					-.2f,-9,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="24" || toothID=="23") {
				line=new LineSimple(
					.5f,-12,0 , 
					.2f,-9,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="27") {
				line=new LineSimple(
					-.5f,-15.5f,0,
					-.1f,-13,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="22") {
				line=new LineSimple(
					.5f,-15.5f,0 ,
					.1f,-13,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="28") {
				line=new LineSimple(
					-.2f,-13.5f,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="21") {
				line=new LineSimple(
					.2f,-13.5f,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="29") {
				line=new LineSimple(
					-.3f,-14,0 ,
					0,-12,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="20") {
				line=new LineSimple(
					.3f,-14,0 ,
					0,-12,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="30") {
				line=new LineSimple(
					.9f,-13.5f,0 , 
					2.2f,-10,0 ,
					2.6f,-7,0 ,
					1.7f,0,0);
				retVal.Add(line);
				line=new LineSimple(
					-4.3f,-13.5f,0 , 
					-4f,-9,0 ,
					-3.3f,-5,0 ,
					-1.7f,0,0 );
				retVal.Add(line);
			}
			if(toothID=="19") {
				line=new LineSimple(
					-.9f,-13.5f,0 , 
					-2.2f,-10,0 ,
					-2.6f,-7,0 ,
					-1.7f,0,0 );
				retVal.Add(line);
				line=new LineSimple(
					4.3f,-13.5f,0 , 
					4f,-9,0 ,
					3.3f,-5,0 ,
					1.7f,0,0  );
				retVal.Add(line);
			}
			if(toothID=="31") {
				line=new LineSimple(
					0,-12.5f,0 , 
					1.8f,-7.5f,0 ,
					2.2f,-4,0 ,
					1.7f,0,0);
				retVal.Add(line);
				line=new LineSimple(
					-3.4f,-12.5f,0 , 
					-3.4f,-8,0 ,
					-3f,-5,0 ,
					-1.7f,0,0);
				retVal.Add(line);
			}
			if(toothID=="18") {
				line=new LineSimple(
					0,-12.5f,0 , 
					-1.8f,-7.5f,0 ,
					-2.2f,-4,0 ,
					-1.7f,0,0 );
				retVal.Add(line);
				line=new LineSimple(
					3.4f,-12.5f,0 , 
					3.4f,-8,0 ,
					3f,-5,0 ,
					1.7f,0,0 );
				retVal.Add(line);
			}
			if(toothID=="32") {
				line=new LineSimple(
					-.7f,-10.5f,0 , 
					.8f,-7.5f,0 ,
					1.7f,-4,0 ,
					1.6f,0,0 );
				retVal.Add(line);
				line=new LineSimple(
					-3.2f,-10.5f,0 , 
					-3.4f,-8,0 ,
					-3f,-5,0 ,
					-1.7f,0,0 );
				retVal.Add(line);
			}
			if(toothID=="17") {
				line=new LineSimple(
					.7f,-10.5f,0 , 
					-.8f,-7.5f,0 ,
					-1.7f,-4,0 ,
					-1.6f,0,0);
				retVal.Add(line);
				line=new LineSimple(
					3.2f,-10.5f,0 , 
					3.4f,-8,0 ,
					3f,-5,0 ,
					1.7f,0,0);
				retVal.Add(line);
			}
			#endregion Mandibular/Lower
			#endregion Permanent Teeth
			#region Primary Teeth
			#region Maxillary/Upper
			if(toothID=="A") {
				line=new LineSimple(
					-3.7f,10.4f,3.4f, 
					-3.6f,7f,3.2f ,
					-3.4f,6f,3.2f ,
					-1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					3.1f,11.1f,3.4f , 
					3.3f,9,3.2f ,
					3f,5,3.2f ,
					1.4f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="J") {
				line=new LineSimple(
					3.7f,10.4f,3.4f, 
					3.6f,7f,3.2f ,
					3.4f,6f,3.2f ,
					1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					-3.1f,11.1f,3.4f , 
					-3.3f,9,3.2f ,
					-3f,5,3.2f ,
					-1.4f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="B") {
				line=new LineSimple(
					-3.7f,9f,3.4f, 
					-3.6f,7f,3.2f ,
					-3.4f,6f,3.2f ,
					-1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					3f,9.6f,3.4f , 
					3.2f,8.8f,3.2f ,
					2.9f,5f,3.2f ,
					1.5f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="I") {
				line=new LineSimple(
					3.7f,9f,3.4f, 
					3.6f,7f,3.2f ,
					3.4f,6f,3.2f ,
					1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					-3f,9.6f,3.4f , 
					-3.2f,8.8f,3.2f ,
					-2.9f,5f,3.2f ,
					-1.5f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="C") {
				line=new LineSimple(
					0,5.5f,0, 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="H") {
				line=new LineSimple(
					0,5.5f,0, 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="D") {
				line=new LineSimple(
					0,6.3f,0, 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="G") {
				line=new LineSimple(
					0,6.3f,0, 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="E") {
				line=new LineSimple(
					0,5,0 , 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="F") {
				line=new LineSimple(
					0,5,0 , 
					0,3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			#endregion Maxillary/Upper
			#region Mandibular/Lower
			if(toothID=="P" || toothID=="Q") {
				line=new LineSimple(
					0,-6.5f,0 , 
					0,-3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="O" || toothID=="N") {
				line=new LineSimple(
					0,-6.5f,0 , 
					0,-3,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="R") {
				line=new LineSimple(
					0,-4.8f,0 , 
					0,-4.5f,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="M") {
				line=new LineSimple(
					0,-4.8f,0 , 
					0,-4.5f,0 ,
					0,0,0 );
				retVal.Add(line);
			}
			if(toothID=="S") {
				line=new LineSimple(
					-3.7f,-8.8f,3.4f, 
					-3.6f,-7f,3.2f ,
					-3.4f,-6f,3.2f ,
					-1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					3.2f,-9.4f,3.4f , 
					3.3f,-7.5f,3.2f ,
					3f,-5f,3.2f ,
					1.4f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="L") {
				line=new LineSimple(
					3.7f,-8.8f,3.4f, 
					3.6f,-7f,3.2f ,
					3.4f,-6f,3.2f ,
					1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					-3.2f,-9.4f,3.4f , 
					-3.3f,-7.5f,3.2f ,
					-3f,-5f,3.2f ,
					-1.4f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="T") {
				line=new LineSimple(
					4.5f,-10.8f,3.4f, 
					4f,-7f,3.2f ,
					3.5f,-6f,3.2f ,
					1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					-5.1f,-10.9f,3.4f , 
					-4.5f,-9,3.2f ,
					-3.5f,-5,3.2f ,
					-1.4f,0,1.1f );
				retVal.Add(line);
			}
			if(toothID=="K") {
				line=new LineSimple(
					-4.5f,-10.8f,3.4f, 
					-4f,-7f,3.2f ,
					-3.5f,-6f,3.2f ,
					-1.5f,0,1.1f);
				retVal.Add(line);
				line=new LineSimple(
					5.1f,-10.9f,3.4f , 
					4.5f,-9,3.2f ,
					3.5f,-5,3.2f ,
					1.4f,0,1.1f );
				retVal.Add(line);
			}
			#endregion Mandibular/Lower
			#endregion Primary Teeth
			return retVal;
		}

		///<summary></summary>
		public LineSimple GetSealantLine() {
			if(IsMaxillary(toothID)){
				return new LineSimple(
					1.5f,-4f,1.5f,
					.75f,-4f,2.25f,
					-.75f,-4f,2.25f,
					-1.5f,-4f,1.5f,
					-1.5f,-4f,.75f,
					1.5f,-4f,-.75f,
					1.5f,-4f,-1.5f,
					.75f,-4f,-2.25f,
					-.75f,-4f,-2.25f,
					-1.5f,-4f,-1.5f);
			}
			else{
				return new LineSimple(
					-1.5f,4f,1.5f,
					-.75f,4f,2.25f,
					.75f,4f,2.25f,
					1.5f,4f,1.5f,
					1.5f,4f,.75f,
					-1.5f,4f,-.75f,
					-1.5f,4f,-1.5f,
					-.75f,4f,-2.25f,
					.75f,4f,-2.25f,
					1.5f,4f,-1.5f);
			}
		}

		public LineSimple GetWatchLine(){
			return new LineSimple(
				0f,0f,0f,
				.8f,-2.65f,0f,
				1.6f,0f,0f,
				2.4f,-2.65f,0f,
				3.2f,0f,0f);
		}

		/*
		///<summary></summary>
		public Triangle GetBUpoly() {
			if(toothID=="1") {
				return new Triangle(
					-1.5f,0,0 , 
					-1.5f,2.3f,0 ,
					0,1.5f,0,
					1.4f,2.3f,0 ,
					1.4f,0,0);
			}
			if(toothID=="16") {
				return new Triangle(
					1.5f,0,0 , 
					1.5f,2.3f,0 ,
					0,1.5f,0,
					-1.4f,2.3f,0 ,
					-1.4f,0,0 );
			}
			if(toothID=="2") {
				return new Triangle(
					-1.8f,0,0 , 
					-1.8f,2.3f,0 ,
					0,1.5f,0,
					1.6f,2.3f,0 ,
					1.6f,0,0 );
			}
			if(toothID=="15") {
				return new Triangle(
					1.8f,0,0 , 
					1.8f,2.3f,0 ,
					0,1.5f,0,
					-1.6f,2.3f,0 ,
					-1.6f,0,0);
			}
			if(toothID=="3") {
				return new Triangle(
					-2.3f,0,0 , 
					-2.3f,2.6f,0 ,
					0,1.7f,0,
					2.1f,2.6f,0 ,
					2.1f,0,0 );
			}
			if(toothID=="14") {
				return new Triangle( 
					2.3f,0,0 , 
					2.3f,2.6f,0 ,
					0,1.7f,0,
					-2.1f,2.6f,0 ,
					-2.1f,0,0 );
			}
			if(toothID=="4"
				|| toothID=="5"
				|| toothID=="6"
				|| toothID=="7"
				|| toothID=="8"
				|| toothID=="9"
				|| toothID=="10"
				|| toothID=="11"
				|| toothID=="12"
				|| toothID=="13"
				) {
				return new Triangle(
					-.8f,0,0 , 
					-.8f,3.5f,0 ,
					.8f,3.5f,0 ,
					.8f,0,0 );
			}
			if(toothID=="23"
				|| toothID=="24"
				|| toothID=="25"
				|| toothID=="26"
				) {
				return new Triangle(
					-.7f,0,0 , 
					-.7f,-3.5f,0 ,
					.7f,-3.5f,0 ,
					.7f,0,0);
			}
			if(toothID=="20"
				|| toothID=="21"
				|| toothID=="22"
				|| toothID=="27"
				|| toothID=="28"
				|| toothID=="29"
				) {
				return new Triangle(
					-.8f,0,0 , 
					-.8f,-3.5f,0 ,
					.8f,-3.5f,0 ,
					.8f,0,0 );
			}
			if(toothID=="30") {
				return new Triangle(
					-2.8f,0,0 , 
					-2.8f,-2.4f,0 ,
					0,-1.5f,0,
					2.3f,-2.4f,0 ,
					2.3f,0,0 );
			}
			if(toothID=="19") {
				return new Triangle(
					2.8f,0,0 , 
					2.8f,-2.4f,0 ,
					0,-1.5f,0,
					-2.3f,-2.4f,0 ,
					-2.3f,0,0 );
			}
			if(toothID=="31") {
				return new Triangle( 
					-2.6f,0,0 , 
					-2.6f,-2.1f,0 ,
					0,-1.5f,0,
					2.3f,-2.1f,0 ,
					2.3f,0.5f,0 );
			}
			if(toothID=="18") {
				return new Triangle(
					2.6f,0,0 , 
					2.6f,-2.1f,0 ,
					0,-1.5f,0,
					-2.3f,-2.1f,0 ,
					-2.3f,0.5f,0 );
			}
			if(toothID=="32") {
				return new Triangle(
					-2.6f,0,0 , 
					-2.6f,-2.1f,0 ,
					0,-1.5f,0,
					2.1f,-2.1f,0 ,
					2.1f,0,0 );
			}
			if(toothID=="17") {
				return new Triangle(
					2.6f,0,0 , 
					2.6f,-2.1f,0 ,
					0,-1.5f,0,
					-2.1f,-2.1f,0 ,
					-2.1f,0,0 );
			}
			return new Triangle();
		}
		*/
	}
}
