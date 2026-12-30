using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Equipments {
		///<summary></summary>
		public static List<Equipment> GetList(DateTime fromDate,DateTime toDate,EnumEquipmentDisplayMode display,string snDesc) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Equipment>>(MethodBase.GetCurrentMethod(),fromDate,toDate,display,snDesc);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//RD-7
				return FilterList(Api.Rows.ApiRows.List<Equipment>(),fromDate,toDate,display,snDesc);
			}
			string command="";
			if(display==EnumEquipmentDisplayMode.Purchased){
				command="SELECT * FROM equipment "
					+"WHERE DatePurchased >= "+POut.Date(fromDate)
					+" AND DatePurchased <= "+POut.Date(toDate)
					+" AND (SerialNumber LIKE '%"+POut.String(snDesc)+"%' OR Description LIKE '%"+POut.String(snDesc)+"%' OR Location LIKE '%"+POut.String(snDesc)+"%')"
					+" ORDER BY DatePurchased,EquipmentNum";
			}
			if(display==EnumEquipmentDisplayMode.Sold) {
				command="SELECT * FROM equipment "
					+"WHERE DateSold >= "+POut.Date(fromDate)
					+" AND DateSold <= "+POut.Date(toDate)
					+" AND (SerialNumber LIKE '%"+POut.String(snDesc)+"%' OR Description LIKE '%"+POut.String(snDesc)+"%' OR Location LIKE '%"+POut.String(snDesc)+"%')"
					+" ORDER BY DatePurchased,EquipmentNum";
			}
			if(display==EnumEquipmentDisplayMode.All) {
				command="SELECT * FROM equipment "
					+"WHERE ((DatePurchased >= "+POut.Date(fromDate)+" AND DatePurchased <= "+POut.Date(toDate)+")"
						+" OR (DateSold >= "+POut.Date(fromDate)+" AND DateSold <= "+POut.Date(toDate)+"))"
					+" AND (SerialNumber LIKE '%"+POut.String(snDesc)+"%' OR Description LIKE '%"+POut.String(snDesc)+"%' OR Location LIKE '%"+POut.String(snDesc)+"%')"
					+" ORDER BY DatePurchased,EquipmentNum";
			}
			return Crud.EquipmentCrud.SelectMany(command);
		}

		///<summary>What the queries of GetList do, for rows that were read whole. Text is found as the database finds it: capitals and accents make no difference.</summary>
		internal static List<Equipment> FilterList(List<Equipment> listEquipments,DateTime fromDate,DateTime toDate,EnumEquipmentDisplayMode display,string snDesc) {
			bool isPurchased=display!=EnumEquipmentDisplayMode.Sold;
			bool isSold=display!=EnumEquipmentDisplayMode.Purchased;
			return listEquipments.FindAll(x => (isPurchased && x.DatePurchased.Date>=fromDate.Date && x.DatePurchased.Date<=toDate.Date
					|| isSold && x.DateSold.Date>=fromDate.Date && x.DateSold.Date<=toDate.Date)
				&& (HasText(x.SerialNumber,snDesc) || HasText(x.Description,snDesc) || HasText(x.Location,snDesc)))
				.OrderBy(x => x.DatePurchased).ThenBy(x => x.EquipmentNum).ToList();
		}

		private static bool HasText(string text,string part) {
			return CultureInfo.InvariantCulture.CompareInfo.IndexOf(text??"",part??"",CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0;
		}

		private static bool IsSameText(string text1,string text2) {
			return string.Compare((text1??"").TrimEnd(),(text2??"").TrimEnd(),CultureInfo.InvariantCulture,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)==0;
		}

		///<summary></summary>
		public static long Insert(Equipment equip) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				equip.EquipmentNum=Meth.GetLong(MethodBase.GetCurrentMethod(),equip);
				return equip.EquipmentNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(equip);
			}
			return Crud.EquipmentCrud.Insert(equip);
		}

		///<summary>equipOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since.</summary>
		public static void Update(Equipment equip,Equipment equipOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),equip,equipOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(equip,equipOld);
				return;
			}
			Crud.EquipmentCrud.Update(equip);
		}

		///<summary></summary>
		public static void Delete(Equipment equip) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),equip);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(equip);
				return;
			}
			string command="DELETE FROM equipment" 
				+" WHERE EquipmentNum = "+POut.Long(equip.EquipmentNum);
 			Db.NonQ(command);
		}

		///<summary>Generates a unique 3 char alphanumeric serialnumber.  Checks to make sure it's not already in use.</summary>
		public static string GenerateSerialNum() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetString(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//RD-7
				List<Equipment> listEquipments=Api.Rows.ApiRows.List<Equipment>();
				return MakeSerialNum(x => listEquipments.Exists(y => IsSameText(y.SerialNumber,x)));
			}
			return MakeSerialNum(IsSerialNumInDb);
		}

		private static bool IsSerialNumInDb(string serialNumber) {
			//No need to check MiddleTierRole; private method.
			return Db.GetScalar("SELECT COUNT(*) FROM equipment WHERE SerialNumber = '"+POut.String(serialNumber)+"'")!="0";
		}

		private static string MakeSerialNum(Func<string,bool> funcIsUsed) {
			string retVal="";
			bool isDuplicate=true;
			Random rand=new Random();
			while(isDuplicate){
				retVal="";
				for(int i=0;i<4;i++) {
					int r=rand.Next(0,34);
					if(r<9) {
						retVal+=(char)('1'+r);//1-9, no zero
					}
					else {
						retVal+=(char)('A'+r-9);
					}
				}
				isDuplicate=funcIsUsed(retVal);
			}
			return retVal;
		}
		
		///<summary>Checks the database for equipment that has the supplied serial number.</summary>
		public static bool HasExisting(Equipment equip) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),equip);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//RD-7
				return Api.Rows.ApiRows.List<Equipment>().Exists(x => x.EquipmentNum!=equip.EquipmentNum && IsSameText(x.SerialNumber,equip.SerialNumber));
			}
			string command="SELECT COUNT(*) FROM equipment WHERE SerialNumber = '"+POut.String(equip.SerialNumber)+"' AND EquipmentNum != "+POut.Long(equip.EquipmentNum);
			if(Db.GetScalar(command)=="0") {
				return false;
			}
			return true;
		}
	}

	public enum EnumEquipmentDisplayMode {
		Purchased,
		Sold,
		All
	}
	


}













