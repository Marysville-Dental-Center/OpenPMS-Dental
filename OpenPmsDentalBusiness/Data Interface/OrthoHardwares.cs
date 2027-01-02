using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class OrthoHardwares{
		///<summary>PARITY-WEB: what Copy to Today asks: how many pieces, and of which day.</summary>
		public static string GetCopyQuestion(int count,DateTime dateExam,bool isSelected) {
			Meth.NoCheckMiddleTierRole();
			string question=isSelected ? (count==1 ? "Copy the selected item for {1} to today?" : "Copy the {0} selected items for {1} to today?")
				: (count==1 ? "Copy the one item shown for {1} to today?" : "Copy the {0} items shown for {1} to today?");
			return string.Format(Lans.g("ContrChart",question),count,dateExam.ToShortDateString());
		}

		#region Methods - Get
		///<summary></summary>
		public static List<OrthoHardware> GetPatientData(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<OrthoHardware>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//PLAIN-READS
				return patNum<=0 ? new List<OrthoHardware>() : Api.Rows.ApiRows.List(new Api.Rows.OrthoHardwareFilter { PatNum=patNum }).OrderBy(x => x.DateExam).ThenBy(x => x.OrthoHardwareType).ThenBy(GetToothInt).ToList();
			}
			string command="SELECT * FROM orthohardware WHERE PatNum = "+POut.Long(patNum);
			List<OrthoHardware> listOrthoHardwares=Crud.OrthoHardwareCrud.SelectMany(command);
			listOrthoHardwares=listOrthoHardwares.OrderBy(x=>x.DateExam).ThenBy(x=>x.OrthoHardwareType).ThenBy(GetToothInt).ToList();

			return listOrthoHardwares;
		}

		///<summary>Returns the int representation of the tooth or range so that proper ordering can take place.</summary>
		private static int GetToothInt(OrthoHardware orthoHardware){
			Meth.NoCheckMiddleTierRole();
			if(orthoHardware.OrthoHardwareType==EnumOrthoHardwareType.Bracket){
				if(Tooth.IsValidDB(orthoHardware.ToothRange)){
					return Tooth.ToInt(orthoHardware.ToothRange);
				}
			}
			if(orthoHardware.OrthoHardwareType==EnumOrthoHardwareType.Elastic){
				string[] stringArrayTeeth=orthoHardware.ToothRange.Split(',');
				if(stringArrayTeeth.Length<1){
					return 0;
				}
				string tooth_id=stringArrayTeeth[0];
				if(Tooth.IsValidDB(tooth_id)){
					return Tooth.ToInt(tooth_id);
				}
			}
			if(orthoHardware.OrthoHardwareType==EnumOrthoHardwareType.Wire){
				string[] stringArrayTeeth=orthoHardware.ToothRange.Split('-');
				if(stringArrayTeeth.Length<1){
					return 0;
				}
				string tooth_id=stringArrayTeeth[0];
				if(Tooth.IsValidDB(tooth_id)){
					return Tooth.ToInt(tooth_id);
				}
			}
			return 0;
		}
		
		/*
		///<summary>Gets one OrthoHardware from the db.</summary>
		public static OrthoHardware GetOne(long orthoHardwareNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<OrthoHardware>(MethodBase.GetCurrentMethod(),orthoHardwareNum);
			}
			return Crud.OrthoHardwareCrud.SelectOne(orthoHardwareNum);
		}*/

		///<summary>The hardware an orthodontic prescription charts today, not stored. textInvalid: what to tell staff when a bracket's tooth is not a tooth, for
		///which and for the ones after it nothing is made; "" otherwise.</summary>
		public static List<OrthoHardware> MakeFromRx(long patNum,OrthoRx orthoRx,OrthoHardwareSpec orthoHardwareSpec,out string textInvalid) {
			Meth.NoCheckMiddleTierRole();
			textInvalid="";
			List<OrthoHardware> listOrthoHardwares=new List<OrthoHardware>();
			if(string.IsNullOrWhiteSpace(orthoRx.ToothRange)) {
				return listOrthoHardwares;//a prescription can be kept without teeth, but hardware is on some
			}
			//A bracket for each tooth; an elastic or a wire over the whole range, which is stored as they keep it (commas, a hyphen).
			string[] stringArrayRanges=orthoHardwareSpec.OrthoHardwareType==EnumOrthoHardwareType.Bracket ? orthoRx.ToothRange.Split(',') : new string[] { orthoRx.ToothRange };
			for(int i=0;i<stringArrayRanges.Length;i++) {
				if(orthoHardwareSpec.OrthoHardwareType==EnumOrthoHardwareType.Bracket && !Tooth.IsValidDB(stringArrayRanges[i])) {
					textInvalid=Lans.g("OrthoHardwares","This ortho prescription has a tooth number that is not valid:")+"\r\n"
						+orthoRx.Description+", "+Lans.g("OrthoHardwares","tooth")+" \""+stringArrayRanges[i]+"\"\r\n\r\n"
						+Lans.g("OrthoHardwares","No bracket was charted for it, nor for the teeth after it. Add those brackets by hand, and correct the teeth of the prescription in Preferences, "
						+"Ortho, Ortho Prescriptions.");
					break;
				}
				listOrthoHardwares.Add(new OrthoHardware { PatNum=patNum,OrthoHardwareType=orthoHardwareSpec.OrthoHardwareType,DateExam=DateTime.Today,
					OrthoHardwareSpecNum=orthoRx.OrthoHardwareSpecNum,ToothRange=stringArrayRanges[i] });
			}
			return listOrthoHardwares;
		}
		#endregion Methods - Get

		///<summary></summary>
		public static long Insert(OrthoHardware orthoHardware){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				orthoHardware.OrthoHardwareNum=Meth.GetLong(MethodBase.GetCurrentMethod(),orthoHardware);
				return orthoHardware.OrthoHardwareNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Insert(orthoHardware);
			}
			return Crud.OrthoHardwareCrud.Insert(orthoHardware);
		}

		///<summary></summary>
		public static void Update(OrthoHardware orthoHardware){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),orthoHardware);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(orthoHardware);
				return;
			}
			Crud.OrthoHardwareCrud.Update(orthoHardware);
		}

		///<summary></summary>
		public static void Delete(long orthoHardwareNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),orthoHardwareNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<OrthoHardware>(orthoHardwareNum);
				return;
			}
			Crud.OrthoHardwareCrud.Delete(orthoHardwareNum);
		}

		///<summary>An elastic is actually a combination of multiple line segements. This calculates all the segments.</summary>
		public static List<OrthoWire> GetElastics(string toothRange,Color colorItem){
			List<OrthoWire> listOrthoWires=new List<OrthoWire>();
			if(toothRange.IsNullOrEmpty()) {
				return listOrthoWires;
			}
			string[] stringArrayTeeth=toothRange.Split(',');
			if(stringArrayTeeth.Length<2){
				return listOrthoWires;
			}
			for(int i=0;i<stringArrayTeeth.Length-1;i++){//loop does not include last tooth
				if(!Tooth.IsValidDB(stringArrayTeeth[i])){
					return listOrthoWires;
				}
				if(!Tooth.IsValidDB(stringArrayTeeth[i+1])){
					return listOrthoWires;
				}
				OrthoWire orthoWire=new OrthoWire();
				orthoWire.OrthoWireType=EnumOrthoWireType.Elastic;
				orthoWire.ColorDraw=colorItem;
				orthoWire.ToothIDstart=stringArrayTeeth[i];
				orthoWire.ToothIDend=stringArrayTeeth[i+1];
				listOrthoWires.Add(orthoWire);
			}
			return listOrthoWires;
		}

		///<summary>A single wire is actually a combination of a bunch of different wire segments. This calculates all the shorter wire segments.</summary>
		public static List<OrthoWire> GetWires(string toothRange,Color colorItem){
			List<OrthoWire> listOrthoWires=new List<OrthoWire>();
			if(toothRange.IsNullOrEmpty()) {
				return listOrthoWires;
			}
			if(toothRange.Contains("-")){
				string[] stringArrayTeeth=toothRange.Split('-');
				if(stringArrayTeeth.Length!=2){
					return listOrthoWires;
				}
				if(!Tooth.IsValidDB(stringArrayTeeth[0])){
					return listOrthoWires;
				}
				if(!Tooth.IsValidDB(stringArrayTeeth[1])){
					return listOrthoWires;
				}
				int int1=Tooth.ToInt(stringArrayTeeth[0]);
				int int2=Tooth.ToInt(stringArrayTeeth[1]);
				if(int1==int2){
					return listOrthoWires;
				}
				if(int1>int2){
					//flip them
					int temp=int1;
					int1=int2;
					int2=temp;
				}
				//They will all be in one arch
				for(int i=int1;i<=int2;i++){
					OrthoWire orthoWire=new OrthoWire();
					orthoWire.OrthoWireType=EnumOrthoWireType.InBracket;
					orthoWire.ColorDraw=colorItem;
					orthoWire.ToothIDstart=Tooth.FromInt(i);
					listOrthoWires.Add(orthoWire);
					if(i<=int2-1){//this gets skipped on the last item of loop
						orthoWire=new OrthoWire();
						orthoWire.OrthoWireType=EnumOrthoWireType.BetweenBrackets;
						orthoWire.ColorDraw=colorItem;
						orthoWire.ToothIDstart=Tooth.FromInt(i);
						orthoWire.ToothIDend=Tooth.FromInt(i+1);
						listOrthoWires.Add(orthoWire);
					}			
				}
			}
			if(toothRange.Contains(",")){

			}
			return listOrthoWires;
		}

		///<summary>Also used for ortho elastics.</summary>
		public class OrthoWire{
			public EnumOrthoWireType OrthoWireType;
			public string ToothIDstart;
			///<summary>Only used for BetweenBracket and Elastic.</summary>
			public string ToothIDend;
			public Color ColorDraw;
		}

		public enum EnumOrthoWireType{
			InBracket,
			BetweenBrackets,
			Elastic
		}

	}

	
}