function ImportMgr(parent) {
	var _self=this;
	var config_64 = 0;
	var isUseCompanyField = 0;
	this._formOpt={		
		"_proAttribute":["ATTR_CODE","ATTR_NAME","ATTR_TYPE","SUM_TYPE","PARENT_CODE","FORMULA","COL_WIDTH" ],
		"_proAttribute2":["ATTR_CODE","ATTR_NAME","ATTR_TYPE","SUM_TYPE","PARENT_CODE","FORMULA","COL_WIDTH", "DISPLAY_ORDER" ],
		"_proIndicator":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA"],
		"_proIndicator2":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA", "ORDER_IDX"],
		"_proIndicator_1":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA", "ALLOW_ADD_ROW"],
		"_proIndicator_2":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA", "ALLOW_ADD_ROW", "FIELD_CODE_LV"],
		"_proIndicator2_1":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA", "ORDER_IDX", "ALLOW_ADD_ROW"],
		"_proIndicator2_2":["IND_INDEX","IND_CODE","IND_NAME","IND_UNIT","PARENT_CODE","IND_TYPE","FIELD_CODE","FORMULA", "ORDER_IDX", "ALLOW_ADD_ROW", "FIELD_CODE_LV"],
		"_grid_id": "grdData",
		"sqlImport":"FNC011_P24",// "RPTNEW026"
		"updateHtmlHeaderObj": "FNC011_U100",
		"sqlGetTenant": "FNC011_S110",
		"sqlGetConfig": "FNC011_S101",
		"sqlGetFieldCompanyConfig": "FNC011_S103",
	};
	this._parent=parent;	
	this.load=doLoad;
	var obj_id;
	var tenant;
	function doLoad() {
		getTenant();
		_initControl();
		_bindEvent();
		if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1){
			const node1 = document.createElement("br");
			document.getElementById("ind_warning").appendChild(node1);
			const node = document.createElement("label");
			const textnode = document.createTextNode("7. Số thứ tự phải là kiểu số nguyên lớn hơn hoặc bằng 0 và tối đa 10 chữ số");
			node.appendChild(textnode);
			document.getElementById("ind_warning").appendChild(node);
			// $('#ind_warning').appendChild("<label></label>")
		}
		if(tenant['CONFIG_54'] && tenant['CONFIG_54'] == 1){
			const node1 = document.createElement("br");
			document.getElementById("attr_warning").appendChild(node1);
			const node = document.createElement("label");
			const textnode = document.createTextNode("10. Số thứ tự phải là kiểu số nguyên lớn hơn hoặc bằng 0 và tối đa 10 chữ số");
			node.appendChild(textnode);
			document.getElementById("attr_warning").appendChild(node);
			// $('#ind_warning').appendChild("<label></label>")
		}
	}
	function _initControl(){
		var _opt=_self._formOpt;
		obj_id=FormObjData.obj_id;
		var sql_par_config = RSUtil.buildParam("", [tenant_id]);
		var result_config = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetConfig, sql_par_config));

		if (result_config != null && result_config != '') {
			config_64 = result_config[0].CONFIG_64;
		}

		let sql_par_get_field_company = RSUtil.buildParam("", [obj_id, tenant_id]);
		let result_field_company = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetFieldCompanyConfig, sql_par_get_field_company));
		if(result_field_company.length > 0){
			isUseCompanyField = result_field_company[0].IS_HAD_COMPANY_FIELD;
		}
	}
	function _bindEvent(type) {
		$('#btnImpJS').change(function(e){
			e.stopImmediatePropagation();
			if(FormObjData.activeTabId == 'aTabAttr') {					
				importFile('ATTR', e);
			} else {
				if(FormObjData.activeTabId == 'aTabInd') {					
					importFile('IND', e);
				}
			}
			$('#btnImpJS').val('');
		});	
		$('#btnCloseImp').on('click', function(e) {
			dlg.close();
			$("#warning").hide();
			$("#ind_warning").hide();
			$("#attr_warning").hide();
		});
		$('#btnDoImp').click(function(e){
			e.stopImmediatePropagation();
			if(FormObjData.activeTabId == 'aTabAttr') {					
				importData('ATTR');
				var objAttr = FormObjData._tabMgr[0];
				if(config_64 == 1){
					objAttr.loadTree_V2();
				}else{
					objAttr.loadTree();
				}
				objAttr.showDesign();
				saveHeaderTable(FormObjData.obj_id.toString());
				var _opt=objAttr._formOpt;
				FormUtil.clearForm(_opt._rightId,"");
			} else {
				if(FormObjData.activeTabId == 'aTabInd') {					
					importData('IND');
					var objInd = FormObjData._tabMgr[1];
					if(config_64 == 1){
						objInd.loadTreeInd_V2();
					}else{
						objInd.loadTree();
					}
					var _opt=objInd._formOpt;
					FormUtil.clearForm(_opt._rightId,"");
				}
			}			
			$('#btnImpJS').val('');
		});
	}

	function saveHeaderTable(obj_id) {
		var _opt = _self._formOpt;
		var htmlHeader = $('#tblReport thead').html();
		console.log(htmlHeader);
		var sql_par = RSUtil.buildParam("", [htmlHeader, obj_id, tenant_id]);
		var ret = jsonrpc.AjaxJson.execute(_opt.updateHtmlHeaderObj, sql_par);
		if (ret != 1) {
			DlgUtil.showMsg("Cập nhật html header table không thành công");
		}
	}

	function importFile(type, oEvent){
		$('#home').css('height', '480px');
		$("#attr_warning").hide();
		$("#ind_warning").hide();
		var _opt=_self._formOpt;
		var importType = type;
		var oFile = oEvent.target.files[0];
		var sFilename = oFile.name;

		var reader = new FileReader();
		var _dataJson = "";
		var _dataCell = "";
		objAttr=new Object();
		reader.onload = function(e) {
			try {
				$("#dLoading").removeClass("hidden");
				var data = e.target.result;
				var wb = XLSX.read(data, {
			        type: 'binary'
			    });
				if(importType=="ATTR"){
					debugger;
					if(tenant['CONFIG_54'] && tenant['CONFIG_54'] == 1) {
						FormObjData.listAttrImport = getDataforExcel("Import", wb, _opt._proAttribute2);
					}else{
						FormObjData.listAttrImport = getDataforExcel("Import", wb, _opt._proAttribute);
					}

					dlg=DlgUtil.buildPopup("divImport","divImport","Danh sách thuộc tính", 1200,600);
					
					$("#" + _opt._grid_id).html('');
					var strHeader = '';
					strHeader += '<thead><tr>';
					strHeader += '<th>Mã thuộc tính</th>';
					strHeader += '<th>Tên thuộc tính</th>';
					strHeader += '<th>Kiểu dữ liệu</th>';
					strHeader += '<th>Kiểu tổng hợp</th>';
					strHeader += '<th>Mã thuộc tính cha</th>';
					strHeader += '<th>Công thức</th>';
					strHeader += '<th>Độ rộng</th>';
					if(tenant['CONFIG_54'] && tenant['CONFIG_54'] == 1){
						strHeader += '<th>Thứ tự hiển thị</th>';
					}
					strHeader += '</tr></thead>';
					var strBody = '';
					strBody += '<tbody>';
					for(var i=0; i< FormObjData.listAttrImport.length; i++){
						var attr = FormObjData.listAttrImport[i];
						strBody += '<tr>';
						strBody += '<td colidx="1" rowidx="'+ (i+1) +'">'+ attr.ATTR_CODE +'</td>'
						strBody += '<td colidx="2" rowidx="'+ (i+1) +'">'+ attr.ATTR_NAME +'</td>'
						strBody += '<td colidx="3" rowidx="'+ (i+1) +'">'+ attr.ATTR_TYPE +'</td>'
						strBody += '<td colidx="4" rowidx="'+ (i+1) +'">'+ attr.SUM_TYPE +'</td>'
						strBody += '<td colidx="5" rowidx="'+ (i+1) +'">'+ attr.PARENT_CODE +'</td>'
						strBody += '<td colidx="6" rowidx="'+ (i+1) +'">'+ attr.FORMULA +'</td>'
						strBody += '<td colidx="7" rowidx="'+ (i+1) +'">'+ attr.COL_WIDTH +'</td>'
						if(tenant['CONFIG_54'] && tenant['CONFIG_54'] == 1){
							strBody += '<td colidx="8" rowidx="'+ (i+1) +'">'+ attr.DISPLAY_ORDER +'</td>'
						}
						strBody += '</tr>';
					}
					strBody += '</tbody>';
					$("#" + _opt._grid_id).html(strHeader + strBody);
				} else {
					if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
						if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
							if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1) {
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator2_2);
							}
							else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3){
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator2_1);
							}
							else {
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator2);
							}
						}
						else {
							FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator2);
						}
					} else {
						if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
							if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1) {
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator_2);
							}
							else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3){
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator_1);
							}
							else {
								FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator);
							}
						}
						else {
							FormObjData.listIndImport = getDataforExcel("Import", wb, _opt._proIndicator);
						}
					}
					dlg=DlgUtil.buildPopup("divImport","divImport","Danh sách chỉ tiêu", 1200,600);
					$("#" + _opt._grid_id).html('');
					var strHeader = '';
					strHeader += '<thead><tr>';
					strHeader += '<th>Chỉ mục</th>';
					strHeader += '<th>Mã chỉ tiêu</th>';
					strHeader += '<th>Tên chỉ tiêu</th>';
					strHeader += '<th>Đơn vị tính</th>';
					strHeader += '<th>Mã chỉ tiêu cha</th>';
					strHeader += '<th>Kiểu chỉ tiêu</th>';
					strHeader += '<th>Mã danh mục</th>';
					strHeader += '<th>Công thức</th>';
					if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1){
						strHeader += '<th>Thứ tự hiển thị</th>';
					}
					if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
						if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1) {
							strHeader += '<th>Thêm chỉ tiêu</th>';
							strHeader += '<th>Chọn lĩnh vực</th>';
						}
						else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3) {
							strHeader += '<th>Thêm chỉ tiêu</th>';
						}
					}
					strHeader += '</tr></thead>';
					var strBody = '';
					strBody += '<tbody>';
					for(var i=0; i< FormObjData.listIndImport.length; i++){
						var ind = FormObjData.listIndImport[i];
						debugger
						strBody += '<tr>';
						strBody += '<td colidx="1" rowidx="'+ (i+1) +'">'+ ind.IND_INDEX +'</td>'
						strBody += '<td colidx="2" rowidx="'+ (i+1) +'">'+ ind.IND_CODE +'</td>'
						strBody += '<td colidx="3" rowidx="'+ (i+1) +'">'+ ind.IND_NAME +'</td>'
						strBody += '<td colidx="4" rowidx="'+ (i+1) +'">'+ ind.IND_UNIT +'</td>'
						strBody += '<td colidx="5" rowidx="'+ (i+1) +'">'+ ind.PARENT_CODE +'</td>'
						strBody += '<td colidx="6" rowidx="'+ (i+1) +'">'+ ind.IND_TYPE +'</td>'
						strBody += '<td colidx="7" rowidx="'+ (i+1) +'">'+ ind.FIELD_CODE +'</td>'
						strBody += '<td colidx="8" rowidx="'+ (i+1) +'">'+ ind.FORMULA +'</td>'
						if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
							strBody += '<td colidx="9" rowidx="'+ (i+1) +'">'+ ind.ORDER_IDX +'</td>'
							if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
								if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1) {
									strBody += '<td colidx="10" rowidx="'+ (i+1) +'">'+ ind.ALLOW_ADD_ROW +'</td>'
									strBody += '<td colidx="11" rowidx="'+ (i+1) +'">'+ ind.FIELD_CODE_LV +'</td>'
								}
								else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3) {
									strBody += '<td colidx="10" rowidx="'+ (i+1) +'">'+ ind.ALLOW_ADD_ROW +'</td>'
								}
							}
						}
						else {
							if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
								if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1) {
									strBody += '<td colidx="10" rowidx="'+ (i+1) +'">'+ ind.ALLOW_ADD_ROW +'</td>'
									strBody += '<td colidx="11" rowidx="'+ (i+1) +'">'+ ind.FIELD_CODE_LV +'</td>'
								}
								else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3) {
									strBody += '<td colidx="10" rowidx="'+ (i+1) +'">'+ ind.ALLOW_ADD_ROW +'</td>'
								}
							}
						}

						strBody += '</tr>';
					}
					strBody += '</tbody>';
					$("#" + _opt._grid_id).html(strHeader + strBody);
				}
				dlg.open();
			} catch (err) {
				console.log(err);
				DlgUtil.showMsg("File không đúng mẫu hoặc dữ liệu bị lỗi, vui lòng kiểm tra lại !");
			}
			$("#dLoading").addClass("hidden");
		};
		reader.readAsBinaryString(oFile);
	}

	function getTenant(){
		var _opt=_self._formOpt;
		var sql_par=RSUtil.buildParam("",[tenant_id]);
		tenant = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetTenant,sql_par))[0];
	}


	function getDataforExcel(sheet, wb, arrayProName, verify) {
		var data = XLSX.utils.sheet_to_json(wb.Sheets[sheet], {header:1});        
		var arrayProTitle = [];
		var verifyRequire = true;
		var fullArray = [];
		var checkFalse = false;
		$.each(
				data,
				function(indexR, valueR) {
					_xlsDataElement = {};
					if (indexR > 0) {

						var objectArray = data[indexR];
						if (objectArray.length == 0) {
							return null;
						}
						var errorCol = "";
						var tempObject = {};
						for (var j = 0; j < arrayProName.length; j++) {
							if (arrayProTitle[j].indexOf('(-)') < 0
									&& !checkEmptyFile(objectArray[j])) {
								verifyRequire = false;
								errorCol = arrayProTitle[j].replace(
										'(-)', "");
							}
							tempObject[arrayProName[j].toUpperCase()] = !checkEmpty(objectArray[j]) ? ''
									: objectArray[j].trim();
						}
						fullArray.push(tempObject);
					} else if (indexR == 0) {
						arrayProTitle = data[indexR];
					}
				});

		if (checkFalse)
			return null;
		return fullArray;
	}
	function importData(type){
		var _opt=_self._formOpt;
		var importType = type;
		var rows;		
		if(importType == 'ATTR'){
			rows = FormObjData.listAttrImport;
		} else if(importType == 'IND'){
			rows = FormObjData.listIndImport;
		}
		var valid=true;
		var codes=[];
		var numCodes=[];
		var numCodesValid=[];
		var stringCodes=[];
		var parent_code=[];
		if(rows.length==0){
			DlgUtil.showMsg("File import không có dữ liệu!");
			dlg.close();
			return;
		}
		if(importType=="ATTR"){

			var attrType= ["1","2","3"];
			var attrSumType= ["1","2","3","4","10"];
			var attr_code_default = ["RN", "IND_CODE", "IND_NAME", "IND_UNIT"];
			for(a=0;a<rows.length;a++)
			 {
				row=rows[a];
				if(row['PARENT_CODE'].trim()!=""){
					parent_code.push(row['PARENT_CODE']);
				}
			 }
			for(a=0;a<rows.length;a++)
			 {
				row=rows[a];
				codes.push(row['ATTR_CODE']);
				if(!parent_code.includes(row['ATTR_CODE'])){
					if(row['ATTR_TYPE'] ==3){
						stringCodes.push(row['ATTR_CODE']);
					}else{
						numCodes.push(row['ATTR_CODE']);
						numCodesValid.push(("{"+row['ATTR_CODE']+"}").toLowerCase());						
						numCodesValid.push(("{MN_INC#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INCMN_PRE#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{YPRE#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{PQY#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{12MPRE#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{PRE#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INC_M#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INC_Q#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INC_CD#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INC_D#"+row['ATTR_CODE']+"}").toLowerCase());
						numCodesValid.push(("{INC_CQ#"+row['ATTR_CODE']+"}").toLowerCase());
					}
				}
			 }
			if(numCodes.length>100 ||stringCodes.length>50 ){
				DlgUtil.showMsg("Số thuộc tính cơ sở (không là cha của thuộc tính nào) kiểu số không được vượt quá 100, kiểu chuỗi không quá 50!");
				return;
			}
			for(a=0;a<rows.length;a++)//start from 1 to ignore title row
			 {
				row=rows[a];
				if(row['ATTR_CODE'].trim()=="" || row['ATTR_CODE'].length>200 || isExist(a,row['ATTR_CODE'],codes)){
				    $("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc');
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
				//kiểm tra xem mã thuộc tính và thuộc tính cha có phải là thuộc tính mặc định không
				if(attr_code_default.includes(row['ATTR_CODE']) == true){
					$("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc');
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
				var result=[];
				var nodes=[];
				var item=[row['ATTR_CODE']];
				result.push(row['ATTR_CODE']);
				findAttrHierachy(rows,item,result,nodes);
				var validParent=codes;
				validParent.push("");				
				if(row['PARENT_CODE'].trim()!="" && (row['PARENT_CODE'].length>200) || (row['PARENT_CODE'].trim()!="" && result.includes(row['PARENT_CODE'])) || !validParent.includes(row['PARENT_CODE'])){
					$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
				//kiểm tra xem mã thuộc tính và thuộc tính cha có phải là thuộc tính mặc định không
				if(attr_code_default.includes(row['PARENT_CODE']) == true){
					$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
			    if(row['ATTR_NAME'].trim()=="" || row['ATTR_NAME'].length>350){
			    	$("#" +_opt._grid_id +" td[colidx='2'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='2'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
			    if(isNaN(row['ATTR_TYPE']) || !attrType.includes(row['ATTR_TYPE'])){
			    	$("#" +_opt._grid_id +" td[colidx='3'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='3'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
			    if((row['SUM_TYPE'].trim()!="" && (isNaN(row['SUM_TYPE'])|| !attrSumType.includes(row['SUM_TYPE'])))){
			    	$("#" +_opt._grid_id +" td[colidx='4'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='4'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
			    if(!validateImpFormula(row['ATTR_CODE'],row['FORMULA'],numCodesValid,row['ATTR_TYPE'])){
			    	$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
					valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
			    if(row['COL_WIDTH'].trim()!="" && (isNaN(row['COL_WIDTH']) || row['COL_WIDTH']<=0 ||row['COL_WIDTH']>99999)){
			    	$("#" +_opt._grid_id +" td[colidx='7'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='7'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
				 if(tenant['CONFIG_54'] && tenant['CONFIG_54'] == 1 && (isNaN(row['DISPLAY_ORDER']) || !Number.isInteger(Number(row['DISPLAY_ORDER'])) || Number(row['DISPLAY_ORDER']) < 0 || Number(row['DISPLAY_ORDER']) > 9999999999)){
					 $("#" +_opt._grid_id +" td[colidx='8'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
					 valid=false;
				 }else{
					 $("#" +_opt._grid_id +" td[colidx='8'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				 }
			 }
			if(!valid){
				$('#home').css('height', '300px');
				$("#attr_warning").show();
				return;
			}
		}else{
			var indType=["1","2","3","4","5","6"];
			for(a=0;a<rows.length;a++)//start from 1 to ignore title row
			 {
				row=rows[a];
				codes.push(row['IND_CODE']);
			 }
			if(codes.length>200 ){
				DlgUtil.showMsg("Số chỉ tiêu không được vượt quá 200!");
				return;
			}
			for(a=0;a<rows.length;a++)//start from 1 to ignore title row
			 {
//			    row=jQuery("#grdData").jqGrid('getRowData', rows[a]);
				row=rows[a];
				if(row['IND_INDEX'].length>100 ){
					$("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='1'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
			    if(row['IND_CODE'].trim()=="" ||row['IND_CODE'].length>150 || isExist(a,row['IND_CODE'],codes)){
			    	$("#" +_opt._grid_id +" td[colidx='2'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='2'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
			    var result=[];
			    var nodes=[];
				var item=[row['IND_CODE']];
				result.push(row['IND_CODE']);
				findIndHierachy(rows,item,result, nodes);
				var validParent=codes;
				validParent.push("");
			    if(row['PARENT_CODE'].trim()!="" && (row['PARENT_CODE'].length>150) ||(row['PARENT_CODE'].trim()!="" && result.includes(row['PARENT_CODE'])) || !validParent.includes(row['PARENT_CODE'])){
			    	$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='5'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
			    if(row['IND_UNIT'].length>100 ){
			    	$("#" +_opt._grid_id +" td[colidx='4'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='4'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
			    if(isNaN(row['IND_TYPE']) || !indType.includes(row['IND_TYPE'])){
			    	$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
			    	valid=false;
			    }else{
			    	$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
			    }
			    if(row['FIELD_CODE'].trim()=="" ||row['FIELD_CODE'].length>128){
			    	$("#" +_opt._grid_id +" td[colidx='7'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
				    valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='7'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
				if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1 && (isNaN(row['ORDER_IDX']) || !Number.isInteger(Number(row['ORDER_IDX'])) || Number(row['ORDER_IDX']) < 0 || Number(row['ORDER_IDX']) > 9999999999)){
					$("#" +_opt._grid_id +" td[colidx='9'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
					valid=false;
				}else{
					$("#" +_opt._grid_id +" td[colidx='9'][rowidx='"+ (a+1) +"']").css('background-color', '#ffffff') ;
				}
				//kiểm tra dữ liệu cột Thêm chỉ tiêu có hợp lệ hay không
				if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0 && row['ALLOW_ADD_ROW'] && row['ALLOW_ADD_ROW'] != 0 && row['ALLOW_ADD_ROW'] != 1) {
					if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
						$("#" +_opt._grid_id +" td[colidx='10'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
						valid=false;
					}
					else {
						$("#" +_opt._grid_id +" td[colidx='10'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
						valid=false;
					}
				}
				if(FormObjData.jsonObj && FormObjData.jsonObj.length > 0 && FormObjData.jsonObj[0].ALLOW_ADD_IND && FormObjData.jsonObj[0].ALLOW_ADD_IND != 0) {
					//kiểm tra báo lỗi khi chỉ tiêu được đánh dấu là thêm chỉ tiêu nhưng không điền mã lĩnh vực
					if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1 && row['ALLOW_ADD_ROW'] == 1 && (!row['FIELD_CODE_LV'] || row['FIELD_CODE_LV'] == '')) {
						if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
							$("#" +_opt._grid_id +" td[colidx='11'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
						else {
							$("#" +_opt._grid_id +" td[colidx='11'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
					}
					//kiểm tra lỗi khi chỉ tiêu được đánh dấu là thêm chỉ tiêu nhưng chọn là kiểu chỉ tiêu bình thường
					else if((FormObjData.jsonObj[0].ALLOW_ADD_IND == 1 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 2 || FormObjData.jsonObj[0].ALLOW_ADD_IND == 3) && row['ALLOW_ADD_ROW'] == 1 && row['IND_TYPE'] && row['IND_TYPE'] == 1) {
						if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
							$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
						else {
							$("#" +_opt._grid_id +" td[colidx='6'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
					}
					//kiểm tra lỗi nhập Cột Chọn lĩnh vực quá số lượng ký tự cho phép
					else if(FormObjData.jsonObj[0].ALLOW_ADD_IND == 1 && row['ALLOW_ADD_ROW'] == 1 && (row['FIELD_CODE_LV'] && row['FIELD_CODE_LV'].length>128)) {
						if(tenant['CONFIG_53'] && tenant['CONFIG_53'] == 1) {
							$("#" +_opt._grid_id +" td[colidx='11'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
						else {
							$("#" +_opt._grid_id +" td[colidx='11'][rowidx='"+ (a+1) +"']").css('background-color', '#ffcccc') ;
							valid=false;
						}
					}
				}
			 }
			if(!valid){
				$('#home').css('height', '350px');				
				$("#ind_warning").show();
				return;
			}
		}
		
		$("#warning").hide();
		$("#ind_warning").hide();
		//Read data from grid
		objAttr.DATA_TYPE=importType;
		objAttr.INPUT_MODE=$("input[name='inputMode']:checked").val();
		objAttr.OBJ_ID=FormObjData.obj_id.toString();
		if(importType=="ATTR"){
			for(i=0;i<rows.length;i++){
				row=rows[i];
				row['ATTR_CODE']= FormUtil.escape(row['ATTR_CODE']);
				row['ATTR_NAME']= FormUtil.escape(row['ATTR_NAME']);
				row['PARENT_CODE']= FormUtil.escape(row['PARENT_CODE']);
			}
			objAttr.COUNT_NUM=numCodes.length+"";
			objAttr.COUNT_STRING=stringCodes.length+"";
			objAttr.NUM_CODES=numCodes.join();
			objAttr.STRING_CODES=stringCodes.join();
		}else{
			for(i=0;i<rows.length;i++){
				row=rows[i];
				row['IND_CODE']= FormUtil.escape(row['IND_CODE']);
				row['IND_NAME']=FormUtil.escape(row['IND_NAME']);
				row['IND_UNIT']=FormUtil.escape(row['IND_UNIT']);
				row['PARENT_CODE']= FormUtil.escape(row['PARENT_CODE']);
			}
		}
		
		objAttr.TENANT_ID=tenant_id+"";
		var orphan_codes=[];
		var orphan_nodes=[];
		if(importType=="ATTR"){
			sortAttr(rows,orphan_codes,orphan_nodes);
			objAttr.DATA=orphan_nodes;
			var rt = JSON.parse(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlImport,JSON.stringify(objAttr)));
			if(rt.MSG_CODE == '-1'){
				alertify.error(rt.MSG_TEXT);
			} else {
				if(rt.MSG_CODE == '-99'){
					alertify.error('Có lỗi khi import file. Bạn hãy check lại file import');
				} else {
					dlg.close();
					DlgUtil.showMsg(rt.MSG_TEXT);
				}
			}
		}else{
			sortInd(rows,orphan_codes,orphan_nodes);
			objAttr.DATA=orphan_nodes;
			objAttr.ALLOW_ADD_IND = FormObjData.jsonObj[0].ALLOW_ADD_IND + "";
			var rt = JSON.parse(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlImport,JSON.stringify(objAttr)));	
			if(rt.MSG_CODE == '-1'){
				alertify.error(rt.MSG_TEXT);
			} else {
				if(rt.MSG_CODE == '-99'){
					alertify.error('Có lỗi khi import file. Bạn hãy check lại file import');
				} else {
					dlg.close();
					var msg=rt.MSG_TEXT;
					if (rt.VAL.length>0) {
						var fieldFailImport = rt.VAL.split(':')[1];
						if(rt.VAL.includes('FIELD_FAIL:')) {
							if(isUseCompanyField == 1){
								msg+="Những chỉ tiêu sau không import được do mã danh mục không tồn tại trong hệ thống hoặc chưa được phân quyền: "+fieldFailImport;

							}else{
								msg+="Những chỉ tiêu sau không import được do mã danh mục không tồn tại trong hệ thống danh mục chỉ tiêu: "+fieldFailImport;
							}
						}
						else {
							msg+="Những chỉ tiêu sau không import được do trường Chọn lĩnh vực không tồn tại trong hệ thống danh mục chỉ tiêu: "+fieldFailImport;
						}
					}
					DlgUtil.showMsg(msg);
				}
			}
		}
	}
	function validateImpFormula(attr_code,formula,numCodesValid,attrType){
		if(formula.length>500){
			return false;
		}
		if(formula.length>0){
			if(attrType==3){
				return false;
			}else{
				var items=findAttr(formula);
				for(var i=0;i<items.length;i++){
					if(items[i]=="{"+row['ATTR_CODE']+"}"
							|| items[i]== "{MN_INC#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INCMN_PRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{YPRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{PQY#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{12MPRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{PRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_M#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_Q#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_CQ#"+row['ATTR_CODE']+"}".toLowerCase()){
						return false;
					}
					if(!numCodesValid.includes(items[i].toLowerCase())){
						return false;
					}
				}
				return validateFormula(formula,attr_code);
			}
		}
		return true;
	}
	function checkEmpty(val) {
		return (val === undefined || val == null || val.length <= 0) ? '' : val;
	}
	function checkEmptyFile(value) {
		if (typeof value == 'undefined' || value == null || value == '') {
			return false;
		}
		return true;
	}
	function isExist(index,item,arr){
		for(i=0;i<arr.length;i++)
		 {
			if(item.trim().toUpperCase()==arr[i].trim().toUpperCase() && index!=i){
				return true;
			}
		 }
		return false;
	}
	function findAttrHierachy(arr,items,result,nodes){
		var new_items=[];
		if(items.length==0) return;
		for(j=0;j<items.length;j++){
			for(i=0;i<arr.length;i++){
				if(result.includes(arr[i].ATTR_CODE)) continue;
				
				if(items[j]==arr[i].PARENT_CODE){
					result.push(arr[i].ATTR_CODE);
					new_items.push(arr[i].ATTR_CODE);
					nodes.push(arr[i]);
				}
			}
		}
		findAttrHierachy(arr,new_items,result,nodes);
	}
	function findIndHierachy(arr,items,result,nodes){
		var new_items=[];
		if(items.length==0) return;
		for(j=0;j<items.length;j++){
			for(i=0;i<arr.length;i++){
				if(result.includes(arr[i].IND_CODE)) continue;
				
				if(items[j]==arr[i].PARENT_CODE){
					result.push(arr[i].IND_CODE);
					new_items.push(arr[i].IND_CODE);
					nodes.push(arr[i]);
				}
			}
		}
		findIndHierachy(arr,new_items,result,nodes);
	}
	function findOrphanIndNode(arr,orphan_codes,orphan_nodes){
		for(i=0;i<arr.length;i++){
			if(arr[i].PARENT_CODE=="" ||arr[i].PARENT_CODE==null){
				orphan_codes.push(arr[i].IND_CODE);
				orphan_nodes.push(arr[i]);
			}
		}
	}
	
	function sortInd(arr,orphan_codes,orphan_nodes){
		findOrphanIndNode(arr,orphan_codes,orphan_nodes);
		var result=[];
		if(orphan_codes.length==0){
			orphan_nodes=arr;
		}else{
			findIndHierachy(arr,orphan_codes,result,orphan_nodes);
		}
	}
	
	function findOrphanAttrNode(arr,orphan_codes,orphan_nodes){
		for(i=0;i<arr.length;i++){
			if(arr[i].PARENT_CODE=="" ||arr[i].PARENT_CODE==null){
				orphan_codes.push(arr[i].ATTR_CODE);
				orphan_nodes.push(arr[i]);
			}
		}
	}
	
	function sortAttr(arr,orphan_codes,orphan_nodes){
		findOrphanAttrNode(arr,orphan_codes,orphan_nodes);
		var result=[];
		if(orphan_codes.length==0){
			orphan_nodes=arr;
		}else{
			findAttrHierachy(arr,orphan_codes,result,orphan_nodes);
		}
	}
	function findAttr(express){
		var arr=[];
		var item="";
		var flag=false;
		for (var i = 0; i < express.length; i++) {
			  if(express.charAt(i)=="{"){
				  flag=true;
			  }
			  if(flag){
				  item=item+express.charAt(i);
			  }
			  if(express.charAt(i)=="}"){
				  flag=false;
				  arr.push(item);
				  item="";
			  }
			  
			}
		return arr;
	}
	
	function findInvalidAttr(expressAttr,listAttr){
		var result=[];
		var flag;
		for(var i=0;i<expressAttr.length;i++){
			flag=true;
			for(var j=0;j<listAttr.length;j++){
				if(expressAttr[i].slice(1,-1)==listAttr[j].ATTR_CODE){
					flag=false;
					break;
				}
			}
			if(flag){
				result.push(expressAttr[i]);
			}
		}
		return result;
	}
	// validate formula
	function validateFormula(formula, attr_code){
		var items=findAttr(formula);
		
		for(var i=0;i<items.length;i++){
			if(items[i]=="{"+attr_code+"}" ||items[i]== "{pre#"+attr_code+"}"){
				return false;
			}
			formula=formula.replace(items[i]," 1 ");
		}
		try{
			eval(formula);
			return true;
		}catch(err){
			return false;
		}
	}
	function validateImpFormula(attr_code,formula,numCodesValid,attrType){
//		console.log(numCodesValid)
		if(formula.length>500){
			return false;
		}
		if(formula.length>0){
			if(attrType==3){
				return false;
			}else{
				var items=findAttr(formula);
				for(var i=0;i<items.length;i++){					
					if(items[i]=="{"+row['ATTR_CODE']+"}" 
							|| items[i]== "{MN_INC#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INCMN_PRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{YPRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{PQY#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{12MPRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{PRE#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_M#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_Q#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_D#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_CD#"+row['ATTR_CODE']+"}".toLowerCase()
							|| items[i]== "{INC_CQ#"+row['ATTR_CODE']+"}".toLowerCase()){
						return false;
					}
					if(!numCodesValid.includes(items[i].toLowerCase())){
						return false;
					}
				}
				return validateFormula(formula,attr_code);
			}
		}
		return true;
	}
}

