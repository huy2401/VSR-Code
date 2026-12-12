FormObjData = {
    obj_id: -1, attr_id: -1, ind_id: -1, rule_id: -1
    , jsonObj: null
};

function MainFormMgr(_container, __opt) {
    var _self = this;
    this._formOpt = {
        "_keyFld": "OBJ_ID",
        "_filterId": "slProgram",
        "_filterParentId": "cboPARENT_ID",
        "_sqlGroupParent": "FNC011_S001",
        "sqlProgram": "FNC011_S35",//"RPT016",
        "_sqlForm": "FNC011_S36",//"RPTNEW001",
        "_leftId": "divListObj",
        "_rightId": "rightPane",
        "_treeSql": "FNC011_S37",//"FNC011B_001",
        "treeId": "divListObj",
        "treeOpt": {
            "parent_icon": "files_folder-14",
            "child_icon": "files_single-content-02",
            "action": [
                [{"icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới"}
                    , {"icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa"}
                    , {"icon": "fa li-icon fa-copy", "action": "item-copy", "title": "Sao chép"}],
                [{"icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới"}
                    , {"icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa"}]
            ],
            "fields": {"id": "id", "parentid": "parent_id", "text": "text", "icon": "icon"}
            , _type: 'tree',
            _selAll: false,
            _maxLevel: 0,
            sqlTree: 'FNC011_S37',//'FNC011B_001',
            sqlSearch: 'FNC011_S38',//'FNC011B_002',
            pathField: 'OBJ_PATH',
            extraFields: 'acttype,icon'
        },

        "sqlParentId": "FNC011_S39",//"RPTNEW014",
        "sqlSubmitType": "FNC011_S40",//"RPTNEW027",
        "sqlSaveObj": "FNC011_P41",//"RPTNEW016",
        "sqlDeleteObj": "FNC011_P42",//"RPTNEW018",
        "fileUploadTextDefault": "Chọn file",
        "sqlInsertSyncStatus": "ADM094_S01",
        "sqlUpdSyncStatus": "ADM094_S02",
        "sqlDelSyncStatus": "ADM094_S03",
        "sqlCheckExistsAssign": "FNC011_S58",
        "sqlCheck": "FNC011_S200",
        "sqlPreData": "FNC003_P03",
        "sqlGetAttrHidden": "FNC003_S13",// 'INPUT037',
        "sql_getAttr_is_remove": "FNC003_S216",
        "sqlHeader_attr_opt": "FNC003_S211",
        "sqlHeader_attr_opt2": "FNC003_S215",
        "sqlHeader": "FNC003_S01",
        "sqlHeader2": "FNC003_S11",
        sqlUpdateShowInAssignRpt: 'FNC011_U01',
        "updateHtmlHeaderObj": "FNC011_U100",
        "sqlTableHeader": "FNC011_S16",//"RPTNEW015",
        "sqlReportType": "FNC011_S101H",
    };

    if (__opt) this._formOpt = __opt;
    this._container = _container;
    this.load = doLoad;
    var _treeMgr = new TreeMgr(_self._formOpt.treeId, _self._formOpt.treeOpt);
    var obj_id;
    var config_30 = 0;
    var config_62 = 0;
    var config_16 = 0;

    function doLoad() {
        _initControl();
        _bindEvent();
    }

    function _initControl() {
        var _opt = _self._formOpt;
        $('#aTplPath1').html(_opt.fileUploadTextDefault);
        ComboUtil.getComboTag(_opt._filterId, _opt.sqlProgram, [{
            "name": "[0]",
            "value": tenant_id
        }], '', '', 'sql', '', false);
        FormObjData.program_id = $('#' + _opt._filterId).val();
        ComboUtil.getComboTag('cboSUBMIT_TYPE_ID', _opt.sqlSubmitType, [], '', '', 'sql', '', false);
        ComboUtil.getComboTag('cboREPORT_TYPE', _opt.sqlReportType, [{
            "name": "[0]",
            "value": tenant_id
        }], '', {value: '-1', text: 'Chọn loại báo cáo'}, 'sql', '', false);
        //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id}], '', '', 'sql', '', false);
        ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
            "name": "[0]",
            "value": FormObjData.program_id
        }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
            "name": "[3]",
            "value": org_id
        }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
            "name": "[6]",
            "value": tenant_id
        }, {"name": "[7]", "value": org_id}, {"name": "[8]", "value": -1}], '', '', 'sql', '', false);
        _self.loadTree();
        FormUtil.clearForm(_opt._rightId, "");
        $('#chkSHOW_IN_ASSIGN_RPT').prop('checked', true);
        _self.validator = new DataValidator("" + _opt._rightId);

        var sql_par_check = RSUtil.buildParam("", [tenant_id]);
        var json_data_check = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlCheck, sql_par_check));
        if (json_data_check != null && json_data_check.length > 0) {
            if (json_data_check[0].CONFIG_30 == 1) {
                config_30 = 1;
            }
            if (json_data_check[0].CONFIG_16 == 1) {
                config_16 = 1;
            }
            if (json_data_check[0].CONFIG_62 == 1) {
                config_62 = 1;
                $('#btnKhoKhan').show();
            }else{
                $('#btnKhoKhan').hide();
            }
            if(json_data_check[0].CONFIG_68 == 1){
                $("#div-COMPANY-FIELD").show();
            }
        }
    }

    function _bindEvent() {
        var _opt = _self._formOpt;
        $('#' + _opt._filterId).change(function () {
            console.log('_opt._filterId change');
            FormObjData.program_id = $(this).val();
            _self.loadTree();
            //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id},{"name": "[3]","value": org_id}], '', '', 'sql', '', false);
            ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                "name": "[0]",
                "value": FormObjData.program_id
            }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                "name": "[3]",
                "value": org_id
            }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                "name": "[6]",
                "value": tenant_id
            }, {"name": "[7]", "value": org_id}, {"name": "[8]", "value": -1}], '', '', 'sql', '', false);
        });
        $('#btnAddObj').click(function () {
            _self._mode == 'addnew';
            FormObjData.prev_obj_id = obj_id;
            obj_id = -1;
            FormObjData.obj_id = obj_id;
            FormUtil.clearForm(_opt._rightId, "");
            $('#aTplPath1').html(_opt.fileUploadTextDefault);
            $('#divTPL_PATH').html('');
            $('#divTPL_PATH').attr('tpl_path', '');
            $('#btnEditObj').hide();
            $('#btnCancelObj').show();
            $('#btnSaveObj').show();
            $('#btnViewDesginObj').hide();
            $('#btnDownloadTemplate').hide();
            $('#chkSHOW_IN_ASSIGN_RPT').prop('checked', true);
            $('#divShowInAssignRpt').show();
            var obj_parent_id = -1;
            var parent_name = "";
            ComboUtil.showValueText(_opt._rightId, "txtGROUP_NAME", obj_parent_id, parent_name);
            ComboUtil.getComboTag('cboREPORT_TYPE', _opt.sqlReportType, [{
                "name": "[0]",
                "value": tenant_id
            }], '', {value: '-1', text: 'Chọn loại báo cáo'}, 'sql', '', false);
            ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                "name": "[0]",
                "value": FormObjData.program_id
            }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                "name": "[3]",
                "value": org_id
            }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                "name": "[6]",
                "value": tenant_id
            }, {"name": "[7]", "value": org_id}, {"name": "[8]", "value": -1}], '', '', 'sql', '', false);
        });
        $('#btnCancelObj').click(function () {
            _self._mode == 'addnew'
            obj_id = FormObjData.prev_obj_id;
            FormObjData.obj_id = obj_id;
            if (obj_id == -1) {
                FormUtil.clearForm(_opt._rightId, "");
                FormUtil.clearForm(_opt._leftId, "");
                $('#aTplPath1').html(_opt.fileUploadTextDefault);
            } else {
                _self.showInfo(FormObjData.jsonObj);
            }
            //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id},{"name": "[3]","value": org_id},{"name": "[4]","value": FormObjData.program_id},{"name": "[5]","value": obj_type},{"name": "[6]","value": tenant_id},{"name": "[7]","value": org_id},{"name": "[8]","value": -1}], '', '', 'sql', '', false);
        });
        $('#btnSaveObj').click(function () {
            _self._mode == 'addnew';
            if (obj_id == undefined) {
                obj_id = -1;
            }
            FormObjData.obj_id = obj_id;
            _self.doSave();
        });
        $('#aTplPath2').click(function (e) {
            if (FormObjData.obj_id != -1 && FormObjData.jsonObj != null && !FormUtil.isEmpty(FormObjData.jsonObj[0].TPL_PATH)) {
                window.location.href = '../xls/parameter/xlsMgr?dataType=temp&obj_id=' + FormObjData.obj_id;
            }
        });
        $('#btnViewDesginObj').click(function () {
            var url = 'manager.jsp?func=page/olap/FNC009&obj_id=' + FormObjData.obj_id + '&oid=' + org_id;
            window.open(url, "xem báo cáo");
        });
        $('#btnDownloadTemplate').click(function () {
            window.location.href = ctx + "/xlsTemplateExp?mode=desgin&tenant_id=" + tenant_id + "&obj_id=" + FormObjData.obj_id + "&org_id=" + org_id;
        });
        $('#txtSearchObj').on("keyup", function (e) {
            if (e.keyCode == 13 || e.which === 13) {
                _self.loadTree();
            }
        });
        $('#fileExcelUpload').change(function (e) {
            e.stopImmediatePropagation();
            var files = document.getElementById('fileExcelUpload').files;
            postFilesExcel(files);
        });
        $('#btnDesignFormulaCell').click(function (e) {
            e.stopImmediatePropagation();
            var url = 'manager.jsp?func=page/olap/FNC072&obj_id=' + FormObjData.obj_id;
            window.open(url, "thiết kế công thức theo cell");
        });
        $('#btnDesignFormulaCell1').click(function (e) {
            e.stopImmediatePropagation();
            var url = 'manager.jsp?func=page/olap/FNC098&obj_id=' + FormObjData.obj_id;
            window.open(url, "thiết kế ô mặc định");
        });
        $('#chkIS_GROUP').click(function (e) {
            if ($('#chkIS_GROUP').prop('checked') == true) {
                $('#divShowInAssignRpt').hide();
            } else {
                $('#divShowInAssignRpt').show();
            }
        });
        $('#chkSHOW_IN_ASSIGN_RPT').click(function (e) {
            if (FormObjData.obj_id != undefined && FormObjData.obj_id != -1) {
                var json_obj = FormObjData.jsonObj;
                if (json_obj != undefined && json_obj != null && json_obj.length > 0 && json_obj[0].IS_GROUP == '0') {
                    var show_in_assgin_rpt = 0;
                    if ($('#chkSHOW_IN_ASSIGN_RPT').prop('checked') == true) {
                        show_in_assgin_rpt = 1;
                    }
                    var _sql_par = RSUtil.buildParam("", [show_in_assgin_rpt, tenant_id, FormObjData.obj_id]);
                    var ret = jsonrpc.AjaxJson.execute(_opt.sqlUpdateShowInAssignRpt, _sql_par);
                    if (parseInt(ret, 0) > 0) {
                        alertify.success("Bạn đã cập nhật trạng thái đang thực hiện thành công!");
                    } else {
                        alertify.error("Bạn đã cập nhật trạng thái đang thực hiện không thành công!");
                    }
                }
            }
        });
    };
    this.loadTree = function () {
        var _self = this;
        var _opt = _self._formOpt;
        console.log('loadTree FormData.program_id=' + FormObjData.program_id);
        var contenSearch = $('#txtSearchObj').val().trim().toUpperCase().replaceAll('%', '!%').replaceAll('_', '!_');
        var sql_par = RSUtil.buildParam("", [tenant_id, FormObjData.program_id, obj_type, org_id]);
        _treeMgr.setOption({par: sql_par});
        _treeMgr.load(contenSearch, 0, 0);

        $('#' + _opt.treeId + ' a[action=item-select').on('click', function () {
            obj_id = $(this).attr('data');
            LoadingUtil.prototype.showLoading(function () {
                console.log('_opt._treeId click');
                console.log('_opt._treeId click obj_id=' + obj_id);
                _loadObj(obj_id);
                _self.showInfo();
            });
        });
        $('#' + _opt.treeId + ' a[action=child-add').on('click', function () {
            console.log('_opt._treeId click');
            var _id = parseInt($(this).attr('data'));
            var _opt = _self._formOpt;
            var sql_par = RSUtil.buildParam("", [tenant_id, _id]);
            var jsonObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._sqlForm, sql_par));
            if (jsonObj != null && jsonObj.length > 0) {
                var objCurrent = jsonObj[0]
                //reset form
                _self._mode == 'addnew';
                obj_id = -1;
                FormObjData.obj_id = obj_id;
                FormUtil.clearForm(_opt._rightId, "");
                //$('#cboPARENT_ID').val(_id).trigger('change');
                ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                    "name": "[0]",
                    "value": FormObjData.program_id
                }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                    "name": "[3]",
                    "value": org_id
                }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                    "name": "[6]",
                    "value": tenant_id
                }, {"name": "[7]", "value": org_id}, {"name": "[8]", "value": -1}], _id, '', 'sql', '', false);
                $('#aTplPath1').html(_opt.fileUploadTextDefault);
                $('#divTPL_PATH').html('');
                $('#divTPL_PATH').attr('tpl_path', '');
                $('#btnEditObj').hide();
                $('#btnCancelObj').show();
                $('#btnSaveObj').show();
                $('#btnViewDesginObj').hide();
                $('#btnDownloadTemplate').hide();
                $('#chkSHOW_IN_ASSIGN_RPT').prop('checked', true);
                $('#divShowInAssignRpt').show();
                //set group là báo cáo đc chọn
                ComboUtil.showValueText("txtGROUP_NAME", objCurrent.OBJ_ID, objCurrent.OBJ_NAME);
                $(".do-nicescroll").getNiceScroll().resize();
            }
        });
        $('#' + _opt.treeId + ' a[action=item-delete').on('click', function () {
            var _id = $(this).attr('data');
            DlgUtil.showConfirm("Bạn có muốn xóa báo cáo?", function (flag) {
                if (flag) {
                    var _opt = _self._formOpt;
                    var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteObj, tenant_id + '$' + _id));
                    if (ret > 0) {
                        alertify.success('Bạn đã xóa báo cáo thành công!');
                        //xóa log tại đây
                    } else {
                        switch (ret) {
                            case -1:
                                alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
                                break;
                            case -2:
                                alertify.error('Bạn không thể xóa báo cáo cha!');
                                break;
                            default:
                                alertify.error('Có lỗi xảy ra khi xóa báo cáo!');
                                break;
                        }
                    }
                    _self.loadTree();
                    FormUtil.clearForm(_opt._rightId, "");
                    $('#aTplPath1').html(_opt.fileUploadTextDefault);
                    $('#btnEditObj').hide();
                    $('#divTPL_PATH').html('');
                    $('#divTPL_PATH').attr('tpl_path', '');
                    $(".do-nicescroll").getNiceScroll().resize();
                }
            });
        });
        $('#' + _opt.treeId + ' a[action=item-copy').on('click', function () {
            var _id = $(this).attr('data');
            var _parent_id = $(this).attr('parent');
            $("#copyObject").modal();
            _copyObj = new CopyObject(FormObjData.program_id, _self, _id, 1, _parent_id).load();

        });
    }

    function _loadObj(_id) {
        console.log('_loadObj=' + _id)
        var _opt = _self._formOpt;
        var sql_par = RSUtil.buildParam("", [tenant_id, obj_id]);
        var jsonObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._sqlForm, sql_par));
        FormObjData.obj_id = _id;
        FormObjData.jsonObj = jsonObj;
    }

    this.setFormData = function (id, objData) {
        FormObjData.obj_id = id;
        FormObjData.jsonObj = objData;
        obj_id = id;
    }

    this.showInfo = function () {
        var _opt = _self._formOpt;
        FormUtil.clearForm(_opt._rightId, "");
        $('#aTplPath1').html(_opt.fileUploadTextDefault);
        console.log('showInfo FormData.program_id=' + FormObjData.program_id);
        var _program_id = '' + FormObjData.program_id;
        var _opt = _self._formOpt;
        var _jsonObj = FormObjData.jsonObj;
        var _obj = _jsonObj[0];
        FormUtil.setObjectToForm(_opt._rightId, "", _obj);
        $('#divTPL_PATH').html(_obj.TPL_PATH.split('/').length > 2 ? _obj.TPL_PATH.split('/')[2] : '');
        $('#divTPL_PATH').attr('tpl_path', _obj.TPL_PATH);
        $('#spObjName1').html(FormUtil.unescape(_obj.OBJ_NAME));
        //nếu báo cáo đã được kích hoạt thì ẩn nút lưu và nút hủy
        $('#btnDesignFormulaCell').hide();
        $('#btnDesignFormulaCell1').hide();
        if (_obj.STATUS == CONST.OBJ_STATUS.ACTIVE) {
            $('#btnCancelObj').hide();
            $('#btnSaveObj').hide();
            $('#btnSave').hide();
            $('#btnSaveOrgType').hide();
            $('#btnAddAttr').hide();
            $('#btnAddInd').hide();
            $('#btnAddRule').hide();
            $('#btnDeleteObjectOrg').hide();
            $('#btnAddObjectOrg').hide();
            if (_obj.IS_GROUP != 1) {
                //var sql_par=RSUtil.buildParam("",[tenant_id, _obj.OBJ_ID]);
                //var jsonCheckExistAssign = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlCheckExistsAssign,sql_par));
                //if(jsonCheckExistAssign.length == 0){
                $('#btnDesignFormulaCell').show();
                //}
                if (_obj.ALLOW_ADD_IND == 0) {
                    $('#btnDesignFormulaCell1').show();
                }
            }
        } else {
            $('#btnCancelObj').show();
            $('#btnSaveObj').show();
            $('#btnSave').show();
            $('#btnSaveOrgType').show();
            $('#btnAddAttr').show();
            $('#btnAddInd').show();
            $('#btnAddRule').show();
            $('#btnDeleteObjectOrg').show();
            $('#btnAddObjectOrg').show();
            $('#btnDesignFormulaCell').hide();
            $('#btnDesignFormulaCell1').hide();
        }
        var isGroup = _obj.IS_GROUP;
        if (isGroup == 0) {
            $('#btnEditObj').show();
            $('#btnViewDesginObj').show();
            $('#btnDownloadTemplate').show();
            $('#divShowInAssignRpt').show();
        } else {
            $('#btnEditObj').hide();
            $('#btnViewDesginObj').hide();
            $('#btnDownloadTemplate').hide();
            $('#divShowInAssignRpt').hide();
        }
        var parent_id = _obj.PARENT_ID;
        if (!parent_id || parent_id === 0 || parent_id === -1)
            $('#' + _self._formOpt._filterParentId).val(-1).trigger('change');
        else
            $('#' + _self._formOpt._filterParentId).val(parent_id).trigger('change');
        $(".do-nicescroll").getNiceScroll().resize();
        if (isGroup === 1)
            //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id}], parent_id, '', 'sql', '', false);
            ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                "name": "[0]",
                "value": FormObjData.program_id
            }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                "name": "[3]",
                "value": org_id
            }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                "name": "[6]",
                "value": tenant_id
            }, {"name": "[7]", "value": org_id}, {
                "name": "[8]",
                "value": _obj.OBJ_ID
            }], parent_id, '', 'sql', '', false);
        else if (!parent_id || parent_id === 0 || parent_id === -1)
            //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id}], '', '', 'sql', '', false);
            ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                "name": "[0]",
                "value": FormObjData.program_id
            }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                "name": "[3]",
                "value": org_id
            }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                "name": "[6]",
                "value": tenant_id
            }, {"name": "[7]", "value": org_id}, {"name": "[8]", "value": _obj.OBJ_ID}], '', '', 'sql', '', false);
        else
            //ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{"name": "[0]","value": FormObjData.program_id},{"name": "[1]","value": obj_type},{"name": "[2]","value": tenant_id}], parent_id, '', 'sql', '', false);
            ComboUtil.getComboTag(_opt._filterParentId, _opt._sqlGroupParent, [{
                "name": "[0]",
                "value": FormObjData.program_id
            }, {"name": "[1]", "value": obj_type}, {"name": "[2]", "value": tenant_id}, {
                "name": "[3]",
                "value": org_id
            }, {"name": "[4]", "value": FormObjData.program_id}, {"name": "[5]", "value": obj_type}, {
                "name": "[6]",
                "value": tenant_id
            }, {"name": "[7]", "value": org_id}, {
                "name": "[8]",
                "value": _obj.OBJ_ID
            }], parent_id, '', 'sql', '', false);

    }

    function pushDataToCache(obj_id, org_id) {
        var _opt = _self._formOpt;
        preData = jsonrpc.AjaxJson.ajaxCALL_SP_O(_opt.sqlPreData, obj_id);
        attr_id = preData[0].ATTR_ID;
        ind_id = preData[0].IND_ID;

        var sql_par2 = RSUtil.buildParam("", [attr_id, attr_id]);

        var sql_par_obj = RSUtil.buildParam("", [obj_id]);

        var sql_par_remove_attr = RSUtil.buildParam("", [obj_id, org_id, tenant_id]);
        var _attrID = ',';
        var listAttrMove = "";
        var _attrRemoveID = ',';

        if (config_16 == 1 || config_16 == '1') {
            listAttrMove = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sql_getAttr_is_remove, sql_par_remove_attr));
            if (listAttrMove != null && listAttrMove != '') {
                for (var j = 0; j < listAttrMove.length; j++) {
                    _attrRemoveID = _attrRemoveID + listAttrMove[j].ATTR_ID + ',';
                }
            }
        }

        var listAttr = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAttrHidden, sql_par_obj));
        var _attrID = ',';


        if (listAttr != null && listAttr != '') {
            for (var i = 0; i < listAttr.length; i++) {
                _attrID = _attrID + listAttr[i].ATTR_ID + ',';
            }

            if (config_16 == 1 || config_16 == '1') {

                var sql_par = RSUtil.buildParam("", [_attrRemoveID, attr_id, _attrRemoveID, attr_id, _attrID]);
                headerData = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader_attr_opt, sql_par));

            } else {
                var sql_par = RSUtil.buildParam("", [attr_id, attr_id, _attrID]);
                headerData = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader2, sql_par));
            }

        } else {
            if (config_16 == 1 || config_16 == '1') {
                var sql_par2 = RSUtil.buildParam("", [_attrRemoveID, attr_id, _attrRemoveID, attr_id]);
                headerData = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader_attr_opt2, sql_par2));

            } else {
                headerData = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader, sql_par2));
            }

        }

        if (config_16 == 1 || config_16 == '1') {
            var sql_par2 = RSUtil.buildParam("", [_attrRemoveID, attr_id, _attrRemoveID, attr_id]);
            headerData2 = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader_attr_opt2, sql_par2));

        } else {
            headerData2 = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlHeader, sql_par2));
        }

        var jsonHeader = new Object();
        jsonHeader.headerData = headerData;
        jsonHeader.headerData2 = headerData2;
        jsonHeader.preData = preData;
        jsonHeader.listAttr = listAttr;


        var dataHazelcast = new Object();
        dataHazelcast.key = "BCQG_Nhaplieu_PUBLIC_" + obj_id;
        dataHazelcast.value = JSON.stringify(jsonHeader);
        dataHazelcast.timeType = 4
        dataHazelcast.timeLife = 100
        var jsonHazelcast = JSON.stringify(dataHazelcast);

        //return;
        $.ajax({
            url: '../writeCache',
            type: 'POST',

            dataType: 'json',
            contentType: 'application/json; charset=utf-8',
            data: jsonHazelcast,
            async: false,
            success: function (data) {
                console.log("----11---rt=" + JSON.stringify(data))
            },
            error: function (data) {
                console.log("----22---rt=" + JSON.stringify(data))
            }
        });
    }

    this.doSave = function () {
        var _self = this;
        var _opt = _self._formOpt;
        var objSave = {};
        var _id = FormObjData.obj_id;
        var valid = _self.validator.validateForm();
        console.log('valid=' + valid);
        if (valid) {
            objSave[_opt._keyFld] = _id.toString();
            FormUtil.setFormToObject(_opt._rightId, '', objSave);
            objSave.TPL_PATH = $('#divTPL_PATH').attr('tpl_path');
            objSave.PROGRAM_ID = FormObjData.program_id;
            objSave.OBJ_TYPE = obj_type;
            objSave.PARENT_ID = $('#' + _opt._filterParentId).val();
            objSave.DECIMAL_PLACES = $('#txtDECIMAL_PLACES').val() == '' ? '0' : $('#txtDECIMAL_PLACES').val();
            if(parseInt(objSave.DECIMAL_PLACES) < 0 || parseInt(objSave.DECIMAL_PLACES) >10){
                DlgUtil.showMsg('Cấu hình số thập phân phải từ 0 đến 10',function(){
                });
                return;
            }
            if (objSave.IS_GROUP == '1') {
                objSave.SHOW_IN_ASSIGN_RPT = '1';
            }
            var ret = jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlSaveObj, tenant_id + '$' + org_id + '$' + JSON.stringify(objSave));
            console.log('doSave.ret=' + ret);
            if (parseInt(ret) > 0) {
                if (_id > 0) {
                    alertify.success('Bạn đã cập nhật báo cáo thành công!');
                    if (config_30 == 1 && objSave.STATUS == 2) {
                        pushDataToCache(_id, org_id)
                    }
                    //tao log sync_status

                    // if(objSave.STATUS==2){
                    // 	var _sql_par = RSUtil.buildParam("", [org_id,objSave.OBJ_CODE,_id]);
                    // 	jsonrpc.AjaxJson.ajaxExecuteQuery(_opt.sqlInsertSyncStatus, _sql_par);
                    // }
                    // else{
                    // 	var _sql_par = RSUtil.buildParam("", [objSave.OBJ_CODE]);
                    // 	jsonrpc.AjaxJson.ajaxExecuteQuery(_opt.sqlDelSyncStatus, _sql_par);
                    // }


                } else {
                    alertify.success('Bạn đã thêm mới báo cáo thành công!');
                }
                obj_id = parseInt(ret);
                FormObjData.obj_id = obj_id;
                _self.loadTree();
                _loadObj(obj_id);
                _self.showInfo();
                _initTable();
            } else {
                switch (parseInt(ret)) {
                    case -1:
                        alertify.error('Mã báo cáo đã đã tồn tại!');
                        break;
                    case -2:
                        alertify.error('Bạn không thể kích hoạt khi báo cáo chưa có thuộc tính chỉ tiêu!');
                        break;
                    case -3:
                        alertify.error('Báo cáo đã được kích hoạt bạn không thể cập nhật!');
                        break;
                    case -4:
                        alertify.error('Bạn không thể kích hoạt nhóm báo cáo!');
                        break;
                    default:
                        if (obj_id > 0) {
                            alertify.error('Có lỗi xảy ra khi cập nhật báo cáo!');
                        } else {
                            alertify.error('Có lỗi xảy ra khi thêm mới báo cáo!');
                        }
                        break;
                }
            }
        }
    }

    function postFilesExcel(files) {
        let returnValue = '';

        var nameArr = files[0].name.split(".");
        if (nameArr[nameArr.length - 1].toLowerCase() != "xlsx".toLowerCase()) {
            alertify.error("Mẫu báo cáo chỉ chấp nhận định dạng xlsx!");
            $('#fileExcelUpload').val('');
            return;
        }
        /*if(isInclSpec(files[0].name)){
            alertify.error("Tên file không được chứa một số kí tự trong ngoặc vuông sau: [$ % ; \' \" ` & \\]!");
        }*/

        if (files.length > 0) {

            var data = new FormData();
            $.each(files, function(key, value){
                var renamedFile = new File([value], xoa_dau(value.name), {
                    type: value.type, // Set the desired MIME type (e.g., text/plain for a text file)
                    lastModified: new Date().getTime(), // Set the last modified timestamp (optional)
                });

                data.append(key, renamedFile);
            });
            data.append('UPLOAD_FOLDER', 'excel_template/' + FormObjData.obj_id);
            data.append('UPLOAD_TYPE', 'uploadTpl');


            $.ajax({
                url: ctx + '/uploadDocument',
                type: 'POST',
                data: data,
                dataType: 'json',
                cache: false,
                processData: false,
                contentType: false,
                success: function (data, textStatus, jqXHR) {
                    if(data.fileUrl == '-1'){
                        alertify.error(data.message);
                    }else {
                        $('#aTplPath1').text(data.fileUrl.split('/').length > 2 ? data.fileUrl.split('/')[2] : '');
                        $('#aTplPath1').attr('tpl_path', data.fileUrl);
                        $('#divTPL_PATH').html(data.fileUrl.split('/').length > 2 ? data.fileUrl.split('/')[2] : '');
                        $('#divTPL_PATH').attr('tpl_path', data.fileUrl);
                    }
                    $('#fileExcelUpload').val('');
                },
                error: function (jqXHR, textStatus, errorThrown) {
                    alertify.error("Upload file không thành công!" + textStatus);
                    $('#fileExcelUpload').val('');
                }
            });
        } else {
            return returnValue;
        }
        return returnValue;
    }


    function _initTable() {
        //kiểm tra xem báo cáo là nhóm hay là báo cáo
        //nếu là báo cáo thì mới hiển thị table
        var _opt = _self._formOpt;
        var jsonObj = FormObjData.jsonObj;
        var obj_id = FormObjData.obj_id;
        console.log('---------------_initTable obj_id=' + obj_id);
        console.log('loadTree dataTree=' + JSON.stringify(jsonObj));
        if (jsonObj != null && jsonObj.length > 0) {
            if (jsonObj[0].IS_GROUP == '0') {
                var sql_par = RSUtil.buildParam("", [tenant_id, obj_id, tenant_id, obj_id]);
                var headerData = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlTableHeader, sql_par));
                var srcHeader = jQuery.grep(headerData, function (n, i) {
                    return (n.IS_LEAF == 1);
                });
                var maxLevel = Math.max.apply(Math, headerData.map(function (o) {
                    return o.LVL;
                }));
                var rows = _buildHdr(headerData, maxLevel);
                var strHeader = '';
                for (var i = 0; i < rows.length; i++) {
                    var cols = rows[i];
                    var strRow = '';
                    strRow += '<tr>';
                    for (var j = 0; j < cols.length; j++) {
                        var col = cols[j];
                        if (col.is_default != 1 || (col.is_default == 1 && col.is_hidden == 0)) {
                            var style = 'width: ' + col.width + 'px; min-width: ' + col.width + 'px;';
                            if (!FormUtil.isEmpty(col.font_size)) {
                                style += 'font-size: ' + col.font_size + 'px;';
                            }
                            if (col.font_type == 1) {
                                style += 'font-weight: bold;';
                            }
                            if (col.font_type == 3) {
                                style += 'font-style: italic;';
                            }
                            if (col.font_type == 4) {
                                style += 'text-decoration: underline;';
                            }
                            if (col.align == 1) {
                                style += 'text-align: left;';
                            }
                            if (col.align == 2) {
                                style += 'text-align: right;';
                            }
                            if (col.align == 3) {
                                style += 'text-align: center;';
                            }

                            strRow += '<th id="th' + col.attr_id + '" rowspan="' + col.rowspan + '" colspan="' + col.colspan + '" style="' + style + '" title="' + col.attr_desc + '">' + col.title + '</th>';
                        }
                    }
                    strRow += '</tr>';
                    strHeader += strRow;
                }
                console.log(strRow);
                // $('#tblReport thead').html(strHeader);
                saveHeaderTable(obj_id, strHeader);
            }
        }
    }


    function _buildHdr(data, maxLevel, type) {
        if (data != null & data.length > 0) {
            var arHdrRow = new Array();
            var widthTable = 0;
            var j = 0;
            var k = 0;
            //reset lại số thứ tự ABC
            for (var i = 0; i < data.length; i++) {
                widthTable = 100;
                var colInfo = new Object();
                colInfo.field = data[i].FIELD;
                colInfo.title = data[i].ATTR_NAME;
                colInfo.attr_id = data[i].ATTR_ID;
                colInfo.attr_desc = data[i].ATTR_DESC;
                colInfo.font_size = data[i].FONT_SIZE_NAME;
                colInfo.font_type = data[i].FONT_TYPE;
                colInfo.align = data[i].ALIGN;
                colInfo.is_default = data[i].IS_DEFAULT;
                colInfo.is_hidden = data[i].IS_HIDDEN;
                colInfo.colspan = parseInt(data[i].CNT_LEAF);
                colInfo.is_leaf = parseInt(data[i].IS_LEAF);
                colInfo.width = parseInt(data[i].COL_WIDTH);
                if (data[i].IS_LEAF == 1)
                    colInfo.rowspan = 1 + maxLevel - parseInt(data[i].LVL);
                else
                    colInfo.rowspan = 1;
                if (arHdrRow[data[i].LVL] == null) {
                    arHdrRow[data[i].LVL] = new Array();
                }
                arHdrRow[data[i].LVL].push(colInfo);
            }
        }
        return arHdrRow;
    }

    function saveHeaderTable(obj_id, htmlHeader) {
        var _opt = _self._formOpt;
        console.log(htmlHeader);
        var sql_par = RSUtil.buildParam("", [htmlHeader, obj_id, tenant_id]);
        var ret = jsonrpc.AjaxJson.execute(_opt.updateHtmlHeaderObj, sql_par);
        if (ret != 1) {
            DlgUtil.showMsg("Cập nhật html header table không thành công");
        }
    }

}

function InfoTabMgr() {
    var _self = this;
    this._formOpt = {
        "_keyFld": "OBJ_ID",
        "_leftId": "divObjInfo",
        "_rightId": "tabObj",
        "_rightTab": "liTabObj",


    };

    //if(__opt) this._formOpt=__opt;
    //this._container=_container;
    this.load = doLoad;
    var _treeMgr = new TreeMgr();
    var obj_id;

    function doLoad(_mode) {
        this._mode = _mode;
        _initControl();
        _bindEvent();
    }

    function _initControl() {
        var _opt = _self._formOpt;
        //console.log('InfoTabMgr FormData.jsonObj='+JSON.stringify(FormData.jsonObj));

    }

    function _bindEvent() {
        var _opt = _self._formOpt;

    }

    this.showInfo = function (objAr) {
        var _opt = _self._formOpt;
        var _jsonObj = FormUtil.copyArray(objAr);//objAr.slice();

        $.map(_jsonObj, function (val, i) {
            val.ALLOW_ADD_IND = (val.ALLOW_ADD_IND == '0' ? 'Không cho phép nhập' : (val.ALLOW_ADD_IND == '1' ? 'Nhập chỉ tiêu trong danh mục' : 'Nhập chỉ tiêu ngoài danh mục'));
            val.IS_GROUP = (val.IS_GROUP == '0' ? 'Báo cáo' : 'Nhóm báo cáo');
            val.COL_INDEX_SHOW = (val.COL_INDEX_SHOW.COL_INDEX_SHOW == '0' ? 'Không hiển thị dòng thứ tự cột' : 'Hiện thị dòng thứ tự cột');
            val.STATUS = (val.STATUS == CONST.OBJ_STATUS.ACTIVE ? 'Kích hoạt' : 'Chưa kích hoạt');
            val.TPL_PATH = (val.TPL_PATH.split('/').length > 2 ? val.TPL_PATH.split('/')[2] : 'Tải file');
        });

        var _obj = _jsonObj[0];
        FormUtil.setObjectToForm(_opt._leftId, "", _obj);
        var _jsonObj = FormObjData.jsonObj;
        _jsonObj = FormUtil.copyArray(_jsonObj);

        $.map(_jsonObj, function (val, i) {
            val.ALLOW_ADD_IND = (val.ALLOW_ADD_IND == '0' ? 'Không cho phép nhập' : (val.ALLOW_ADD_IND == '1' ? 'Nhập chỉ tiêu trong danh mục' : 'Nhập chỉ tiêu ngoài danh mục'));
            val.IS_GROUP = (val.IS_GROUP == '0' ? 'Báo cáo' : 'Nhóm báo cáo');
            val.COL_INDEX_SHOW = (val.COL_INDEX_SHOW.COL_INDEX_SHOW == '0' ? 'Không hiển thị dòng thứ tự cột' : 'Hiện thị dòng thứ tự cột');
            val.STATUS = (val.STATUS == CONST.OBJ_STATUS.ACTIVE ? 'Kích hoạt' : 'Chưa kích hoạt');
            val.TPL_PATH = (val.TPL_PATH.split('/').length > 2 ? val.TPL_PATH.split('/')[2] : 'Tải file');
        });
    }

}

function xoa_dau(str) {
    str = str.replace(/à|á|ạ|ả|ã|â|ầ|ấ|ậ|ẩ|ẫ|ă|ằ|ắ|ặ|ẳ|ẵ/g, "a");
    str = str.replace(/è|é|ẹ|ẻ|ẽ|ê|ề|ế|ệ|ể|ễ/g, "e");
    str = str.replace(/ì|í|ị|ỉ|ĩ/g, "i");
    str = str.replace(/ò|ó|ọ|ỏ|õ|ô|ồ|ố|ộ|ổ|ỗ|ơ|ờ|ớ|ợ|ở|ỡ/g, "o");
    str = str.replace(/ù|ú|ụ|ủ|ũ|ư|ừ|ứ|ự|ử|ữ/g, "u");
    str = str.replace(/ỳ|ý|ỵ|ỷ|ỹ/g, "y");
    str = str.replace(/đ/g, "d");
    str = str.replace(/À|Á|Ạ|Ả|Ã|Â|Ầ|Ấ|Ậ|Ẩ|Ẫ|Ă|Ằ|Ắ|Ặ|Ẳ|Ẵ/g, "A");
    str = str.replace(/È|É|Ẹ|Ẻ|Ẽ|Ê|Ề|Ế|Ệ|Ể|Ễ/g, "E");
    str = str.replace(/Ì|Í|Ị|Ỉ|Ĩ/g, "I");
    str = str.replace(/Ò|Ó|Ọ|Ỏ|Õ|Ô|Ồ|Ố|Ộ|Ổ|Ỗ|Ơ|Ờ|Ớ|Ợ|Ở|Ỡ/g, "O");
    str = str.replace(/Ù|Ú|Ụ|Ủ|Ũ|Ư|Ừ|Ứ|Ự|Ử|Ữ/g, "U");
    str = str.replace(/Ỳ|Ý|Ỵ|Ỷ|Ỹ/g, "Y");
    str = str.replace(/Đ/g, "D");
    str = str.replace(/[^a-zA-Z0-9._]/g, '');
    return str;
}

