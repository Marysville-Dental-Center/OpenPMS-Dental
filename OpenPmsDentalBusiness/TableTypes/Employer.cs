using System;
using System.Collections;

namespace OpenPmsDentalBusiness{

	///<summary>Most insurance plans are organized by employer.  This table keeps track of the list of employers.  The address fields were added at one point, but I don't know why they don't show in the program in order to edit.  Nobody has noticed their absence even though it's been a few years, so for now we are just using the EmpName and not the address.</summary>
	[Serializable]
	public class Employer:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long EmployerNum;
		///<summary>Name of the employer.</summary>
		public string EmpName;
		///<summary>.</summary>
		public string Address {
			get { return GetIfKnown(_address,nameof(Address)); }
			set { _address=value; }
		}
		[ColumnField(nameof(Address))]
		private string _address;
		///<summary>Second line of address.</summary>
		public string Address2 {
			get { return GetIfKnown(_address2,nameof(Address2)); }
			set { _address2=value; }
		}
		[ColumnField(nameof(Address2))]
		private string _address2;
		///<summary>.</summary>
		public string City {
			get { return GetIfKnown(_city,nameof(City)); }
			set { _city=value; }
		}
		[ColumnField(nameof(City))]
		private string _city;
		///<summary>2 char in the US.</summary>
		public string State {
			get { return GetIfKnown(_state,nameof(State)); }
			set { _state=value; }
		}
		[ColumnField(nameof(State))]
		private string _state;
		///<summary>.</summary>
		public string Zip {
			get { return GetIfKnown(_zip,nameof(Zip)); }
			set { _zip=value; }
		}
		[ColumnField(nameof(Zip))]
		private string _zip;
		///<summary>Includes any punctuation.</summary>
		public string Phone {
			get { return GetIfKnown(_phone,nameof(Phone)); }
			set { _phone=value; }
		}
		[ColumnField(nameof(Phone))]
		private string _phone;

		public Employer Copy() {
			return (Employer)this.MemberwiseClone();
		}
	}

}













