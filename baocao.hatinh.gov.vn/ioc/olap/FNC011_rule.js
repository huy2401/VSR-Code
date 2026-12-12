function RuleTabMgr() {
	var _self=this;
	this._formOpt={
		"_keyFld":"RULE_ID",
		"_leftId":"divListRule",
		"_rightId":"tabRule",
		"_rightTab":"liTabRule",		
		"_treeId": "divTvRule",
		"_treeSql":"FNC011_S43",// "RPTNEW006",
		"treeId": "divTvRule",
		"treeOpt": {
            "parent_icon": "files_folder-14",
            "child_icon": "files_single-content-02",
            "parent": [{ "icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa" }],
            "child": [],
            "fields":{"id":"id","parentid":"parent_id","text":"text"}
			,_type:'tree',
			_selAll:false,
			_maxLevel:0,
			sqlTree:'FNC011_S44',//'FNC011B_007',
        },
		"sqlSaveRule":"FNC011_P45",//"RPTNEW022",
		"sqlDeleteRule":"FNC011_P46",//"RPTNEW023",
		"sqlGetRuleDetail": "FNC011_S47",//"FNC011B_008",
		"sqlGetAllAttr":"FNC011_S48",// "FNC011B_009",
	};
		
	this.load=doLoad;
	var _treeMgr = new TreeMgr(_self._formOpt.treeId,_self._formOpt.treeOpt);
	var obj_id; 
	function doLoad() {
		_initControl();
		_bindEvent();
	}
	function _initControl(){		
		var _opt=_self._formOpt;
		obj_id=FormObjData.obj_id;
		FormUtil.clearForm(_opt._rightId,"");
		_self.loadTree();
		_self.validator = new DataValidator("" + _opt._rightId);
	}
	function _bindEvent() {
		var _opt=_self._formOpt;
		$('#btnAddRule').click(function(){
			rule_id = -1;
			FormObjData.rule_id=-1;
			FormUtil.clearForm(_opt._rightId,"");
			$(".do-nicescroll").getNiceScroll().resize();
		});
	}
	this.loadTree = function () {
        var _self = this;
        var _opt = _self._formOpt;
        console.log('---------------loadTree obj_id='+obj_id);
        var sql_par=RSUtil.buildParam("",[tenant_id, obj_id]);
        _treeMgr.setOption({par:sql_par});
		_treeMgr.load('',0,0);
        $('#'+_opt._treeId+' a[action=item-select').on('click', function () {
			console.log('_opt._treeId click');
			var _opt=_self._formOpt;
			rule_id = $(this).attr('data');
			FormObjData.rule_id=rule_id;
			_self.showInfo(rule_id);
			//viewAttr(attr_id);
        });
        $('#'+_opt._treeId+' a[action=item-delete').on('click', function () {
        	var _id = $(this).attr('data');        
        	DlgUtil.showConfirm("Bạn có muốn xóa ràng buộc?",function(flag) {
				if(flag){
					var _opt=_self._formOpt;					
					var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteRule, tenant_id+'$'+obj_id+'$'+_id));
					if(ret > 0){
						alertify.success('Bạn đã xóa ràng buộc thành công!');	
						_self.loadTree();
						FormUtil.clearForm(_opt._rightId,"");
					} else {
						switch (ret) {
							case -1:
								alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
								break;								
							default:
								alertify.error('Có lỗi xảy ra khi xóa ràng buộc!');					
								break;
						}
					}
				}
        	});
        });
    }
	this.showInfo=function(_id) {
		var _opt=_self._formOpt;
		var sql_par=RSUtil.buildParam("",[tenant_id, obj_id, _id]);
        var oneObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetRuleDetail,sql_par));	   
		
		if(oneObj != null && oneObj.length > 0){	
			var _rec=oneObj[0];
			FormUtil.setObjectToForm(_opt._rightId,"",_rec);
		}
	}
	
	this.doSave = function () {
		console.log('Rule doSave');
		var _self = this;
		var _opt=_self._formOpt;
		var objSave = {};
		var obj_id=FormObjData.obj_id;
		var _id=FormObjData.rule_id;
		var valid = _self.validator.validateForm();
		//alert('valid='+valid);
		if (valid) {
			objSave[_opt._keyFld] = _id.toString();
			FormUtil.setFormToObject(_opt._rightId, '', objSave);
			//LẤY DANH SÁCH THUÔC TÍNH CỦA BÁO CÁO			
			var sql_par = RSUtil.buildParam("",[tenant_id, obj_id]);
			var jsonAttr = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAllAttr, sql_par));			
			var checkRule = validateFormula(objSave.OBJ_RULE, jsonAttr);
			if(checkRule.err > 0){
				console.log('Rule doSave objSave='+JSON.stringify(objSave));
				var ret = jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveRule, tenant_id+'$'+obj_id+'$'+JSON.stringify(objSave));
				console.log('Rule doSave ret='+ret);
				ret=parseInt(ret);
				
				if(ret > 0){					
					if(_id > 0){
						alertify.success('Bạn đã cập nhật ràng buộc thành công!');
					} else {
						alertify.success('Bạn đã thêm mới ràng buộc thành công!');
					}
					FormObjData.rule_id=ret;
					_self.loadTree();
				} else {
					if(_id > 0){
						alertify.error('Có lỗi xảy ra khi cập nhật ràng buộc!');
					} else {
						alertify.error('Có lỗi xảy ra khi thêm mới ràng buộc!');
					}
				}
			} else {
				alertify.error(checkRule.msg);
			}
		}
	}
	function validateFormula(_formula, jsonAttr){	
		try {
			var _formulaTmp = FormUtil.unescape(_formula);
			if(jsonAttr!= null && jsonAttr.length > 0){
				var _fd = _formula.match(/\{(.*?)\}/ig);
				//kiểm tra xem các thành phần có đúng mã thuộc tính không
				for(var i = 0; i< _fd.length; i++) {
					var item = _fd[i].replace('{', '').replace('}','');				
					var jsonAttrTmp =  jQuery.grep(jsonAttr, function (n, i) {
			            return (n.ATTR_CODE == item);
			        });	
					if(jsonAttrTmp.length == 0) {
						return {err:-2, msg: 'Thuộc tính ' + item + ' chưa được khai báo'};
					}
					//kiểm tra kiểu thuộc tính có phải là default ko
					if(jsonAttrTmp[0].IS_DEFAULT == 1){
						return {err:-5, msg: 'Thuộc tính ' + item + ' không hợp lệ do là thuộc tính mặc định'};
					}
					//kiểm tra kiểu thuộc tính có phải là string ko
					if(jsonAttrTmp[0].ATTR_TYPE == CONST.ATTR_TYPE.STRING){
						return {err:-4, msg: 'Thuộc tính ' + item + ' không hợp lệ do có kiểu là string'};
					}
					//kiểm tra thuộc tính công thức có con hay không
					//nếu có con thì không cho phép nhập					
					if(jsonAttrTmp[0].IS_LEAF == 0){
						return {err:-3, msg: 'Thuộc tính ' + item + ' là thuộc tính cha nên không được thêm trong ràng buộc'};
					}
				}
				//kiểm tra công thức
				for(var i = 0; i< _fd.length; i++) {
					_formulaTmp = _formulaTmp.replace(_fd[i], '1');				
				}
				try{
					var checkRule = Number.isFinite(eval(_formulaTmp));		//nếu công thực thực thị là chia cho 0 thì vẫn cho phép		
					return {err:1, msg: ''};
				}catch(ex){
					return {err:-99, msg: 'Không xác định được công thức'};
				}
				
			} else {
				return {err:-1, msg: 'Thuộc tính chưa được khai báo'};
			}
		} catch(e){
			return {err:-99, msg: 'Không xác định được công thức'};
		}		
	}
}

