function CopyObject(program_id,parent , _id, obj_type, parent_id) {

	var _self=this;
	this._formOpt={
		"_sqlForm":"FNC011_S21",
		"_filterIdCP":"slProgramCP",
		"_filterGroupId":"slGroupIdCP",
		"_sqlGroup":"FNC011_S001"
	};
	this.load=doLoad;
	this.parent=parent;
	var obj_id;
	var jsonObj;
	function doLoad(strOrgType) {
		_initControl();
		_bindEvent();

	}
	function _initControl(){
		var _opt = _self._formOpt;
		ComboUtil.getComboTag(_opt._filterIdCP, parent._formOpt.sqlProgram, [{"name": "[0]","value": tenant_id}], $('#slProgram').val(), '', 'sql', '', false);
		ComboUtil.getComboTag(_opt._filterGroupId, _opt._sqlGroup, [{"name": "[0]","value": program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id},{"name": "[3]","value": org_id},{"name": "[4]","value": program_id},{"name": "[5]","value": obj_type},{"name": "[6]","value": tenant_id},{"name": "[7]","value": org_id},{"name": "[8]","value": _id}], parent_id, '', 'sql', '', false);
		var sql_par=RSUtil.buildParam("",[tenant_id, _id]);
        jsonObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._sqlForm,sql_par));
        if(jsonObj != null && jsonObj.length > 0){
			$('#objOrgin').val(FormUtil.unescape(jsonObj[0].OBJ_CODE)+' - '+FormUtil.unescape(jsonObj[0].OBJ_NAME));
        	$("#cp_txtOBJ_GROUP").val(FormUtil.unescape(jsonObj[0].GROUP_NAME));
        	$("#cp_txtOBJ_CODE").val(FormUtil.unescape(jsonObj[0].OBJ_CODE)+"_Copy");
        	$("#cp_txtOBJ_NAME").val(FormUtil.unescape(jsonObj[0].OBJ_NAME)+"_Copy");
			$("#cp_txtOBJ_ID").val(_id);
			if(jsonObj[0].PARENT_ID && jsonObj[0].PARENT_ID!==0 && jsonObj[0].PARENT_ID!==-1)
				$('#slGroupIdCP').val(jsonObj[0].PARENT_ID).trigger('change');
        }
	}
	function _bindEvent() {
		var _opt=_self._formOpt;
		$('#slProgramCP').change(function () {
			ComboUtil.getComboTag(_opt._filterGroupId, _opt._sqlGroup, [{"name": "[0]","value": $('#'+_opt._filterIdCP).val()},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id},{"name": "[3]","value": org_id}], '', '', 'sql', '', false);
		});
			$('#btnCopy').click(function(e){
			_self.validator = new DataValidator("copyObject");
			var valid=_self.validator.validateForm();
			if(!valid){
				return;
			}
			var obj = new Object();
			FormUtil.setFormToObject("copyObject", "cp_", obj);
			var sql_par=obj.OBJ_ID+"$"+FormUtil.escape(obj.OBJ_CODE)+"$"+FormUtil.escape(obj.OBJ_NAME)+"$"+$('#'+_opt._filterGroupId).val()+"$"+org_id+"$"+$('#'+_opt._filterIdCP).val()+"$"+tenant_id;
			var sql_cp=(obj_type==1)?"FNC011_P22":"FNC011_P23";
			var rt = JSON.parse(jsonrpc.AjaxJson.ajaxCALL_SP_S(sql_cp, sql_par));
			if(rt.MSG_CODE==1){
				_self.parent.loadTree();
                e.stopImmediatePropagation();
				$('#copyObject').modal('toggle');
				DlgUtil.showConfirm("Sao chép thành công! Bạn có muốn chuyển đến báo cáo mới?", function (flag) {
					if (flag) {
						$('#slProgram').val($('#'+_opt._filterIdCP).val()).trigger('change');
						_loadObj(rt.VAL.split(',')[1]);
						_self.parent.showInfo();
					}
				});
				// $('#copyObject').modal('toggle');
				// e.stopImmediatePropagation();
				// alertify.success(rt.MSG_TEXT);

			}else{
				e.stopImmediatePropagation();
				alertify.error(rt.MSG_TEXT);
			}

		});
		/*$('#btnClosePopupCopy').click(function(){
			$('#copyObject').modal('toggle');
		});*/
	}

    function _loadObj(_id) {
        console.log('_loadObj='+_id);
        var _opt=_self.parent._formOpt;
        var sql_par=RSUtil.buildParam("",[tenant_id, _id]);
        var jsonObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._sqlForm,sql_par));
        _self.parent.setFormData(_id,jsonObj);
    }
}
