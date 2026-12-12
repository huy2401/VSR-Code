/*
 * Chức năng: THIẾT KẾ BÁO CÁO SỐ LIỆU - TAB THUỘC TÍNH
 * Phiên bản: 1.0
 * Ngày tạo: -	Người tạo: -
 * -----------------------------------------------------
 * Ngày sửa: 17/07/2020		Người sửa: Nguyễn Văn Đồng
 * Nội dung: Bổ sung option theo TTBCQG-3912
 * -----------------------------------------------------
 * Ngày sửa: 31/08/2020		Người sửa: Nguyễn Văn Đồng
 * Nội dung: Fix bug TTBCQG-4313,4321,4339,4325,4328,4317,4310,4333
 * -----------------------------------------------------
 */

function AttrTabMgr() {
    var _self = this;
    var config_64 = 0;
    this._formOpt = {
        "_keyFld": "ATTR_ID",
        "_leftId": "divTrrAttr",
        "_rightId": "tabAttr",
        "_rightTab": "liTabAttr",
        "_treeId": "divTvAttr",
        "_treeSql": "FNC011_S08",
        "treeId": "divTvAttr",
        "treeOpt": {
            "parent_icon": "files_folder-14",
            "child_icon": "files_single-content-02",
            "parent": [{"icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới"}
                , {"icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa"}],
            "child": [
                {"icon": "-ap li-icon icon-plus", "action": "child-add", "title": "Thêm mới"}
                , {"icon": "-ap li-icon icon-trash", "action": "item-delete", "title": "Xóa"}],
            "fields": {"id": "id", "parentid": "parent_id", "text": "text"}
            , _type: 'tree',
            _selAll: false,
            _maxLevel: 0,
            sqlTree: 'FNC011_S09',
        },
        "sqlGetConfig": "FNC011_S101",
        "sqlAttrTypeAll": "FNC011_S10",//"RPT005",
        "sqlAttrType": "FNC011_S100",//"RPT005",
        "sqlAttrTypeString": "FNC011_S102",//"RPT005",
        "sqlSumType": "FNC011_S11",//"RPT018",
        "sqlFontSize": "FNC011_S12",//"RPTNEW007",
        "sqlFontType": "FNC011_S13",//"RPTNEW008",
        "sqlAlign": "FNC011_S14",//"RPTNEW009",
        "sqlParentId": "FNC011_S15",//"RPTNEW010",
        "sqlTableHeader": "FNC011_S16",//"RPTNEW015",
        "sqlSaveAttr": "FNC011_P17",//"RPTNEW017",
        "sqlSaveAttr_V2": "FNC011_P17_V2",//"RPTNEW017",
        // "sqlSaveAttr": "FNC011_P101",//"RPTNEW017",
        "sqlDeleteAttr": "FNC011_P18",//"RPTNEW019",
        "sqlGetAttrDetail": "FNC011_S19",//"FNC011B_003",
        "sqlGetAllAttr": "FNC011_S20",//"FNC011B_009",
        "sqlGetAttrCategory": "FNC011_S50",
        "_sqlGetComfieldType": "SRC004_S01",
        "_sqlGetComfieldType2": "FNC011_S54",
        "sqlComboField": "FNC011_S53",
        "_sqlGetComfieldParentId": "SRC004_S02",
        "_sqlGetComfieldParentId_Search": "SRC004_S03",
        "_sqlGetComfieldParentId2": "FNC011_S55",
        "_sqlGetComfieldParentId_Search2": "FNC011_S56",
        "fontSizeDefault": "4",
        "fontTypeDefault": "2",
        "alignDefault": "3",
        "_gridObj": "grdObj",
        "_gridObj2": "grdObj2",
        "_gridLeftOpt": {
            "_grid": ",STATE,50,0,ck,c;Mã danh mục,FIELD_CODE,115,0,f,l;Tên danh mục,FIELD_NAME,400,0,f,l;Mã danh mục cha,PARENT_CODE,140,0,f,l;Tên danh mục cha,PARENT_NAME,160,0,f,l;Mã loại danh mục,FIELD_TYPE_CODE,144,0,f,l;Tên loại danh mục,FIELD_TYPE_NAME,160,0,f,l",
            "_gridSql1": "FNC011_S51",
            "_gridSql2": "FNC011_S52",
        },
        "updateHtmlHeaderObj": "FNC011_U100",
        "sqlGetTenant": "FNC011_S110",
    };

    this.load = doLoad;
    this.showDesign = _initTable;
    var _treeMgr = new TreeMgr(_self._formOpt.treeId, _self._formOpt.treeOpt);
    var obj_id;
    var importAttrMgr;
    var fieldParent = -2;
    var fieldParent2 = -2;
    var slcField = [];
    var addEXTM = 0;
    var tenant;

    function doLoad() {
        getTenant();
        _initControl();
        _bindEvent();
    }

    function _initControl() {
        var _opt = _self._formOpt;
        obj_id = FormObjData.obj_id;
        FormUtil.clearForm(_opt._rightId, "");
        var sql_par_config = RSUtil.buildParam("", [tenant_id]);
        var result_config = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetConfig, sql_par_config));

        if (result_config != null && result_config != '') {
            config_check = result_config[0].CONFIG_11;
            addEXTM = result_config[0].CONFIG_41;
            config_64 = result_config[0].CONFIG_64;
        }
        if (config_check == 1 || config_check == '1') {
            ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrTypeAll, [], '', '', 'sql', '', false);
        } else {
            ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrType, [], '', '', 'sql', '', false);
        }


        ComboUtil.getComboTag('cboSUM_TYPE', _opt.sqlSumType, [], '', '', 'sql', '', false);
        ComboUtil.getComboTag('cboFONT_SIZE', _opt.sqlFontSize, [], _opt.fontSizeDefault, '', 'sql', '', false);
        ComboUtil.getComboTag('cboFONT_TYPE', _opt.sqlFontType, [], _opt.fontTypeDefault, '', 'sql', '', false);
        ComboUtil.getComboTag('cboALIGN', _opt.sqlAlign, [], _opt.alignDefault, '', 'sql', '', false);
        ComboUtil.getComboTag('cboATTR_CATEGORY', _opt.sqlGetAttrCategory, [], '', {
            value: -1,
            text: 'Chọn loại thuộc tính'
        }, 'sql', '', false);
        ComboUtil.getComboTag("cboFIELD_TYPE", _opt._sqlGetComfieldType, [{
            "name": "[0]",
            "value": tenant_id
        }], '', '', 'sql', '', false);
        _self._cboFieldType2();
        // _self._loadParent();
        // _self._loadParent2();
        if(config_64 == 1){
            _self.loadTree_V2()
        }else{
            _self.loadTree();
        }
        _loadComboField();
        _self.validator = new DataValidator("" + _opt._rightId);
        _bindTabModal();


        if (tenant['CONFIG_54'] != 1) {
            $('#div_txtDISPLAY_ORDER').hide();
        } else {
            $('#div_txtDISPLAY_ORDER').show();
            $('#txtDISPLAY_ORDER').val(0);
        }


    }

    function _bindEvent() {
        var _opt = _self._formOpt;
        $('#btnAddAttr').click(function () {
            FormUtil.clearForm(_opt._rightId, "");
            FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY", "txtATTR_CODE", "cboATTR_TYPE", "cboSUM_TYPE"], []);
            _self._mode = 'addnew';
            FormObjData.attr_id = -1;
            var attr_parent_id = -1;
            var parent_name = "";
            ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME", attr_parent_id, parent_name);
            $('#cboATTR_CATEGORY').val('-1').trigger('change');
            slcField = [];
            _loadComboField();
            $(".do-nicescroll").getNiceScroll().resize();
        });
        $('#cboATTR_TYPE').change(function () {
            if (($(this).val() == 4 || $(this).val() == '4') || ($(this).val() == 5 || $(this).val() == '5')) {
                FormUtil.setEnabledCtl(_opt._rightId, [], ["txtFORMULA", "chkROW_PRIORITY"]);
                $('#txtFORMULA').val('');
                $('#chkROW_PRIORITY').prop('checked', false);
                if ($(this).val() == 5 || $(this).val() == '5') {
                    $('#cboSUM_TYPE').val(10)
                    //$('#cboSUM_TYPE').val(10)
                    $("#cboSUM_TYPE").prop('disabled', true);
                } else {
                    $("#cboSUM_TYPE").prop('disabled', false);
                }
            } else {
                var _attrCategory = $('#cboATTR_CATEGORY').val();
                if (_attrCategory != CONST.ATTR_CATEGORY.GROUP && _attrCategory != CONST.ATTR_CATEGORY.LIST) {
                    FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY"], []);
                }
            }
        })

        $('#cboATTR_CATEGORY').change(function () {
            $('.attr-category').hide();
            FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY"], []);
            if ($(this).val() == CONST.ATTR_CATEGORY.GROUP) {
                if (config_check == 1 || config_check == '1') {
                    ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrTypeAll, [], '', '', 'sql', '', false);
                } else {
                    ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrType, [], '', '', 'sql', '', false);
                }
                $('#divATTR_CATEGORY_GROUP').show();
                FormUtil.setEnabledCtl(_opt._rightId, [], ["txtFORMULA", "chkROW_PRIORITY"]);
                $('#txtFORMULA').val('');
                $('#chkROW_PRIORITY').prop('checked', false);
            } else if ($(this).val() == CONST.ATTR_CATEGORY.LIST) {
                ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrTypeString, [], '', '', 'sql', '', false);
                $('#divATTR_CATEGORY_LIST').show();
                FormUtil.setEnabledCtl(_opt._rightId, [], ["txtFORMULA", "chkROW_PRIORITY"]);
                $('#txtFORMULA').val('');
                $('#chkROW_PRIORITY').prop('checked', false);
            } else {
                if (config_check == 1 || config_check == '1') {
                    ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrTypeAll, [], '', '', 'sql', '', false);
                } else {
                    ComboUtil.getComboTag('cboATTR_TYPE', _opt.sqlAttrType, [], '', '', 'sql', '', false);
                }
                var _attrType = $('#cboATTR_TYPE').val();
                if (((_attrType == 4 || _attrType == '4')) || ((_attrType == 5 || _attrType == '5'))) {
                    FormUtil.setEnabledCtl(_opt._rightId, [], ["txtFORMULA", "chkROW_PRIORITY"]);
                    $('#txtFORMULA').val('');
                    $('#chkROW_PRIORITY').prop('checked', false);
                    if ($(this).val() == 5 || $(this).val() == '5') {
                        $('#cboSUM_TYPE').val(10)
                        //$('#cboSUM_TYPE').val(10)
                        $("#cboSUM_TYPE").prop('disabled', true);
                    } else {
                        $("#cboSUM_TYPE").prop('disabled', false);
                    }
                }
            }
        })

        $('#btnDanhMuc').click(function (e) {
            NProgress.start();
            setTimeout(function () {
                $('#liTabDaChonDM').find('a').trigger('click');
                $('#btnResetOption').click();
                $('#btnResetOption2').click();
                $(".do-nicescroll").getNiceScroll().resize();
                _self._loadParent();
                _self._loadParent2();
                $('#modalDanhMuc').modal('show');
                NProgress.done();
            }, 100);
        })

        $('#btndoSearch').on('click', function (e) {
            e.stopImmediatePropagation();
            _loadGridDM1();
        })

        $('#btndoSearch2').on('click', function (e) {
            e.stopImmediatePropagation();
            _loadGridDM2();
        })

        $('#btnResetOption').on('click', function (e) {
            e.stopImmediatePropagation();
            fieldParent = -2;
            FormUtil.clearForm("divMainSearch", "");
            $('#cboFIELD_TYPE').val(-1);
            $('#cboFIELD_TYPE').trigger('change');
            _self._loadParent();
            _loadGridDM1();
        })

        $('#btnResetOption2').on('click', function (e) {
            e.stopImmediatePropagation();
            fieldParent2 = -2;
            FormUtil.clearForm("divMainSearch2", "");
            $('#cboFIELD_TYPE2').val(-1);
            $('#cboFIELD_TYPE2').trigger('change');
            _self._loadParent2();
            _loadGridDM2();
        })

        $('#cboFIELD_TYPE').on('select2:select', function (e) {
            _self._loadParent();
            if ($('#txtFIELD_ID').val() == '') {
                fieldParent = -2;
            }
            _loadGridDM1();
        });

        $('#cboFIELD_TYPE2').on('select2:select', function (e) {
            _self._loadParent2();
            if ($('#txtFIELD_ID').val() == '') {
                fieldParent2 = -2;
            }
            _loadGridDM2();
        });

        $('#btnCloseDialogDM').click(function (e) {
            e.stopImmediatePropagation();
            $('#modalDanhMuc').modal('hide');
        })

        $('#btnAddDanhMuc').click(function (e) {
            e.stopImmediatePropagation();
            let selectedRow = $('#grdObj').bootstrapTable('getSelections');
            if (selectedRow.length == 0) {
                alertify.error("Chưa có danh mục nào được chọn!");
                return;
            }
            if (selectedRow.length + slcField.length > 200) {
                alertify.error("Số lượng danh mục vui lòng chọn ≤ 200 danh mục!");
                return;
            }

            for (var i = 0; i < selectedRow.length; i++) {
                if (!slcField.includes(selectedRow[i].FIELD_ID)) {
                    slcField.push(selectedRow[i].FIELD_ID);
                }
            }
            _loadGridDM();
            _loadComboField();
            _self._cboFieldType2();
        })

        $('#btnRemoveDanhMuc').click(function (e) {
            e.stopImmediatePropagation();
            let selectedRow = $('#grdObj2').bootstrapTable('getSelections');
            if (selectedRow.length == 0) {
                alertify.error("Chưa có danh mục nào được chọn!");
                return;
            }

            for (var i = 0; i < selectedRow.length; i++) {
                slcField = slcField.filter(function (item) {
                    return item != selectedRow[i].FIELD_ID
                })
            }
            _loadGridDM();
            _loadComboField();
            _self._cboFieldType2();
        })

    }

    this._cboFieldType2 = function () {
        var _opt = _self._formOpt;
        var _slcField = ',' + slcField.toString() + ',';
        ComboUtil.getComboTag("cboFIELD_TYPE2", _opt._sqlGetComfieldType2, [{
            "name": "[0]",
            "value": tenant_id
        }, {"name": "[1]", "value": _slcField}], '', '', 'sql', '', false);
    }
    this._loadParent = function () {
        var _opt = _self._formOpt;
        var fieldType = $('#cboFIELD_TYPE').val();
        var _sql_parField = RSUtil.buildParam("", [tenant_id, fieldType, fieldType]);
        $('#txtFIELD_ID').comboTree({
            title: "Chọn danh mục cha"
            , sql: _opt._sqlGetComfieldParentId//"SRC004_S02"
            , sql_par: _sql_parField
            , sql_search: _opt._sqlGetComfieldParentId_Search//"SRC004_S03"
            , onClick: function (id, text) {
                var FIELD_ID = id;
                $('#txtFIELD_ID').val(text.title);
                if (FIELD_ID) {
                    fieldParent = FIELD_ID;
                    _loadGridDM1();
                    $('.do-nicescroll').getNiceScroll().resize();
                }
            },
            renderNode: function (event, data) {
                var node = data.node;
                var $span = $(node.span);
                $span.find('> span.fancytree-icon').removeClass('fancytree-icon').addClass('ico-report-group');
            }
        });
    }

    this._loadParent2 = function () {
        var _opt = _self._formOpt;
        var fieldType = $('#cboFIELD_TYPE2').val();
        var _slcField = ',' + slcField.toString() + ',';
        var _sql_parField = RSUtil.buildParam("", [tenant_id, fieldType, fieldType]);
        $('#txtFIELD_ID2').comboTree({
            title: "Chọn danh mục cha"
            , sql: _opt._sqlGetComfieldParentId2//"SRC004_S02"
            , sql_par: _sql_parField
            , sql_search: _opt._sqlGetComfieldParentId_Search2//"SRC004_S03"
            , onClick: function (id, text) {
                var FIELD_ID = id;
                $('#txtFIELD_ID2').val(text.title);
                if (FIELD_ID) {
                    fieldParent2 = FIELD_ID;
                    _loadGridDM2();
                    $('.do-nicescroll').getNiceScroll().resize();
                }
            },
            renderNode: function (event, data) {
                var node = data.node;
                var $span = $(node.span);
                $span.find('> span.fancytree-icon').removeClass('fancytree-icon').addClass('ico-report-group');
            }
        });
    }
    this.loadTree = function () {
        var _self = this;
        var _opt = _self._formOpt;
        console.log('---------------loadTree obj_id=' + obj_id);
        var sql_par = RSUtil.buildParam("", [tenant_id, obj_id]);
        _treeMgr.setOption({par: sql_par});
        _treeMgr.load('', 0, 0);
        FormObjData.attr_id = -1;
        slcField=[]
        $('#' + _opt._treeId + ' a[action=item-select').on('click', function () {
            console.log('_opt._treeId click');
            var _opt = _self._formOpt;
            var _id = $(this).attr('data');
            FormObjData.attr_id = _id;
            _self.showInfo(_id);
        });
        $('#' + _opt._treeId + ' a[action=child-add').on('click', function () {
            var _opt = _self._formOpt;
            var _id = $(this).attr('data');
            var sql_par = RSUtil.buildParam("", [tenant_id, obj_id, _id]);
            var jsonAttr = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAttrDetail, sql_par));
            if (jsonAttr[0].IS_DEFAULT == 1) {
                alertify.error("Không được thêm thuộc tính con cho thuộc tính mặc định!");
                return;
            } else {
                FormUtil.clearForm(_opt._rightId, "");
                FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY", "txtATTR_CODE", "cboATTR_TYPE", "cboSUM_TYPE"], []);
                _self._mode = 'addnew';
                FormObjData.attr_id = -1;
                var attr_parent_id = _id;
                var parent_name = jsonAttr[0].ATTR_NAME;
                ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME", attr_parent_id, parent_name);
                $(".do-nicescroll").getNiceScroll().resize();
            }
        });
        $('#' + _opt._treeId + ' a[action=item-delete').on('click', function () {
            var _id = $(this).attr('data');
            DlgUtil.showConfirm("Bạn có muốn xóa thuộc tính?", function (flag) {
                if (flag) {
                    var _opt = _self._formOpt;
                    //kiểm tra xem có con không
                    var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteAttr, tenant_id + '$' + obj_id + '$' + _id));
                    if (ret > 0) {
                        alertify.success('Bạn đã xóa thuộc tính thành công!');
                        _self.loadTree();
                        _self.showDesign();
                        saveHeaderTable(obj_id);
                        FormUtil.clearForm(_opt._rightId, "");
                    } else {
                        switch (ret) {
                            case -1:
                                alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
                                break;
                            case -2:
                                alertify.error('Bạn không được xóa thuộc tính mặc định!');
                                break;
                            case -3:
                                alertify.error('Bạn không được xóa thuộc tính cha!');
                                break;
                            default:
                                alertify.error('Có lỗi xảy ra khi xóa thuộc tính!');
                                break;
                        }
                    }
                }
            });
        });
    }
    this.loadTree_V2 = function () {
        var jsonObj=FormObjData.jsonObj;
        var check = true;
        var dataTree = [];
        let dataSend = {"tenant_id": tenant_id, "obj_id": obj_id};
        $.ajax({
            url: "../BuildTree",
            type: 'POST',
            dataType: 'json',
            contentType: 'application/json; charset=utf-8',
            data: JSON.stringify(dataSend),
            success: function (treeData) {
                console.log(treeData)
                if ($("#divTvAttr").data("ui-fancytree")) {
                    $("#divTvAttr").fancytree("destroy");
                }

                $("#divTvAttr").fancytree({
                    extensions: ["dnd", "filter"],
                    source: treeData,
                    icon: true,
                    init: function(event, data) {
                        setTimeout(function() {
                            $("#divTvAttr .fancytree-container").getNiceScroll().remove();
                            $("#divTvAttr .fancytree-container").niceScroll({
                                cursorcolor: "#ffffff",
                                cursorwidth: "0px",
                                autohidemode: false
                            });
                        }, 100);
                    },

                    activate: function (event, data) {
                        let node = data.node;
                        var _opt = _self._formOpt;
                        FormObjData.attr_id = node.key;
                        _self.showInfo(node.key);
                    },

                    dnd: {
                        autoExpandMS: 400,
                        preventVoidMoves: true,
                        preventRecursiveMoves: true,
                        scroll: true, // Bắt buộc để FancyTree tự cuộn
                        scrollParent: function(node) {
                            return document.getElementById("divTvAttr").querySelector(".fancytree-container");
                        },

                        dragStart: function (node, data) {
                            // Nếu node bị lock -> cấm kéo luôn
                            if(jsonObj[0].STATUS == CONST.OBJ_STATUS.ACTIVE){
                                alertify.error("Báo cáo đã kích hoạt không thể kéo thả thuộc tính!");
                                $("#divTvAttr").fancytree("destroy", true);
                                _self.loadTree_V2();
                                return false;
                            }
                            if (node.data.locked) {
                                alertify.error("Không thể kéo thả thuộc tính mặc định!");
                                $("#divTvAttr").fancytree("destroy", true);
                                _self.loadTree_V2();
                                return false;
                            }
                            return true;
                        },

                        dragEnter: function (targetNode, data) {
                            if (targetNode.data.locked) {
                                return false; // hoặc return []; nếu bạn muốn chặn hoàn toàn
                            }

                            // Nếu khác parent thì không cho
                            if (!data.otherNode.parent || !targetNode.parent ||
                                data.otherNode.parent.key !== targetNode.parent.key) {
                                return false;
                            }

                            // Nếu muốn tinh chỉnh chỉ cấm "before" node bị khóa:
                            const modes = ["before", "after"];
                            if (targetNode.data.locked) {
                                return ["after"]; // chỉ cho kéo sau node bị khóa
                            }
                            return modes;
                        },

                        dragDrop: function (targetNode, data) {
                            // ✅ THỰC HIỆN KÉO THẢ
                            window.lastMovedNodeKey = data.otherNode.key; // Lưu lại key của node đã di chuyển để expand sau này
                            data.otherNode.moveTo(targetNode, data.hitMode);
                            // ✅ Gửi toàn bộ cấu trúc tree
                            let tree = $("#divTvAttr").fancytree("getTree");
                            let jsonTree = getTreeAsJson(tree.rootNode.children);

                            // Gửi JSON toàn bộ tree sau khi kéo
                            LoadingUtil.prototype.showLoading(() => {
                                $.ajax({
                                    url: "../ReIndexAtribute",
                                    method: "POST",
                                    async: false,
                                    contentType: "application/json",
                                    data: JSON.stringify(jsonTree),
                                    success: function () {
                                        _self.loadTree_V2();
                                        LoadingUtil.prototype.showLoading(function () {
                                            const tree = $("#divTvAttr").fancytree("getTree");

                                            // ✅ Nếu có node được lưu từ trước thì expand node cha nó (hoặc bản thân nó)
                                            if (window.lastMovedNodeKey) {
                                                let node = tree.getNodeByKey(window.lastMovedNodeKey);
                                                if (node) {
                                                    node.makeVisible(); // Scroll tới nếu bị khuất
                                                    node.setActive(true); // Active node đó
                                                    node.scrollIntoView({ align: "center" });
                                                    // node.setExpanded(true); // Expand nếu có con
                                                }

                                                // ✅ Clear sau khi sử dụng
                                                window.lastMovedNodeKey = null;
                                            }
                                        }); // delay để đảm bảo tree đã render xong
                                        alertify.success("Kéo thả thuộc tính thành công!");
                                        _initTable();
                                    },
                                    error: function () {
                                        alertify.error("Lỗi kéo thả thuộc tính!");
                                        _self.loadTree_V2();
                                        _initTable();
                                    }
                                });
                            })
                        }
                    },

                    renderNode: function (event, data) {
                        let node = data.node;
                        let $span = $(node.span);

                        $span.find("img").remove();
                        $span.find(".custom-icon").remove();
                        $span.find('.node-actions').remove();

                        if (node.data.icon) {
                            let $icon = $("<span>")
                                .addClass("custom-icon " + node.data.icon)
                                .css({
                                    marginRight: "6px",
                                    display: "inline-block",
                                    fontSize: "20px",
                                    color: "#CE7A58"
                                });
                            $span.find(".fancytree-title").prepend($icon);
                        }

                        // Menu ⋮
                        const $actions = $(`
                        <span class="node-actions" ">
                        <span class="icon -ap icon-dots-three-vertical"></span>
                        <div class="action-menu">
                            <div class="action-add" style="padding: 5px 10px; cursor: pointer;"><span style="display: inline; color: #CE7A58" class="-ap li-icon icon-plus"></span> Thêm mới</div>
                            <div class="action-delete" style="padding: 5px 10px; cursor: pointer;"><span style="display: inline; color: #CE7A58" class="-ap li-icon icon-trash"></span> Xóa</div>
                        </div>
                        </span>
                    `).appendTo($span);


                        $actions.off('click').on('click', function (e) {
                            e.stopPropagation();
                            $('.action-menu').not($(this).find('.action-menu')).hide();
                            $(this).find('.action-menu').toggle();
                        });

                        $actions.find('.action-add').on('click', function (e) {
                            e.stopPropagation();
                            $(".action-menu").hide();
                            var _opt = _self._formOpt;
                            var _id = node.key;
                            var sql_par = RSUtil.buildParam("", [tenant_id, obj_id, _id]);
                            var jsonAttr = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAttrDetail, sql_par));

                            if (jsonAttr[0].IS_DEFAULT == 1) {
                                alertify.error("Không được thêm thuộc tính con cho thuộc tính mặc định!");
                                return;
                            }

                            FormUtil.clearForm(_opt._rightId, "");
                            FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY", "txtATTR_CODE", "cboATTR_TYPE", "cboSUM_TYPE"], []);
                            _self._mode = 'addnew';
                            FormObjData.attr_id = -1;
                            ComboUtil.showValueText(_opt._rightId, "txtPARENT_NAME", _id, jsonAttr[0].ATTR_NAME);
                            $(".do-nicescroll").getNiceScroll().resize();
                            $(document).off('click.hideActionMenu').on('click.hideActionMenu', function () {
                                $(".action-menu").hide();
                            });
                        });

                        $actions.find('.action-delete').on('click', function (e) {
                            e.stopPropagation();
                            $(".action-menu").hide();
                            var _id = node.key;
                            DlgUtil.showConfirm("Bạn có muốn xóa thuộc tính?", function (flag) {
                                if (flag) {
                                    var _opt = _self._formOpt;
                                    //kiểm tra xem có con không
                                    var ret = parseInt(jsonrpc.AjaxJson.ajaxCALL_SP_S(_opt.sqlDeleteAttr, tenant_id + '$' + obj_id + '$' + _id));
                                    if (ret > 0) {
                                        alertify.success('Bạn đã xóa thuộc tính thành công!');
                                        _self.loadTree_V2();
                                        _self.showDesign();
                                        saveHeaderTable(obj_id);
                                        FormUtil.clearForm(_opt._rightId, "");
                                    } else {
                                        switch (ret) {
                                            case -1:
                                                alertify.error('Báo cáo đã được kích hoạt không thể xóa!');
                                                break;
                                            case -2:
                                                alertify.error('Bạn không được xóa thuộc tính mặc định!');
                                                break;
                                            case -3:
                                                alertify.error('Bạn không được xóa thuộc tính cha!');
                                                break;
                                            default:
                                                alertify.error('Có lỗi xảy ra khi xóa thuộc tính!');
                                                break;
                                        }
                                    }
                                }
                            });
                        });
                        $(document).off('click.hideActionMenu').on('click.hideActionMenu', function () {
                            $(".action-menu").hide();
                        });
                    }
                });
            },
            error: function () {
                console.log("Lỗi lấy dữ liệu cây");
            }
        });
    };

    function getTreeAsJson(nodes) {
        return nodes.map(node => {
            return {
                id: node.key,
                title: node.title,
                locked: node.data.locked || false,
                children: node.children ? getTreeAsJson(node.children) : []
            };
        });
    }

    this.showInfo = function (_id) {
        var _opt = _self._formOpt;
        var sql_par = RSUtil.buildParam("", [tenant_id, obj_id, _id]);
        var oneObj = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAttrDetail, sql_par));
        if (oneObj != null && oneObj.length > 0) {
            var _rec = oneObj[0];
            if (_rec.IS_DEFAULT == 1) {
                $('#divAttrDefault').show();
                FormUtil.setEnabledCtl(_opt._rightId, [], ["txtFORMULA", "chkROW_PRIORITY", "txtATTR_CODE", "cboATTR_TYPE", "cboSUM_TYPE"]);
            } else {
                $('#divAttrDefault').hide();
                FormUtil.setEnabledCtl(_opt._rightId, ["txtFORMULA", "chkROW_PRIORITY", "txtATTR_CODE", "cboATTR_TYPE", "cboSUM_TYPE"], []);
            }
            FormUtil.setObjectToForm(_opt._rightId, "", _rec);
            if (_rec.ATTR_CATEGORY == CONST.ATTR_CATEGORY.GROUP) {
                $('#txtATTR_CATEGORY_GROUP').val(_rec.ATTR_CATEGORY_VAL);
            } else if (_rec.ATTR_CATEGORY == CONST.ATTR_CATEGORY.LIST) {
                slcField = [];
                if (!_rec.ATTR_CATEGORY_VALUE) {
                    slcField = _rec.ATTR_CATEGORY_VAL.split(',');
                    _loadComboField();
                }
            } else {
                $('#txtATTR_CATEGORY_GROUP').val('');
                slcField = [];
                _loadComboField();
            }

            if (!_rec.DISPLAY_ORDER) {
                $('#txtDISPLAY_ORDER').val("");
            }


            $('#cboATTR_CATEGORY').val(_rec.ATTR_CATEGORY).trigger('change');
            $('#cboATTR_TYPE').val(_rec.ATTR_TYPE).trigger('change');
            if (_rec.ROW_PRIORITY == 1) {
                $('#chkROW_PRIORITY').prop('checked', true);
            } else {
                $('#chkROW_PRIORITY').prop('checked', false);
            }
            $('#txtFORMULA').val(_rec.FORMULA);
        }
        _initTable();
    }

    function _loadComboField() {
        var _opt = _self._formOpt;
        $('#cboATTR_CATEGORY_VAL').multiselect({
            buttonText: function (options, select) {
                if (options.length == 0) {
                    return 'Chọn danh mục';
                }
                var labels = [];
                options.each(function () {
                    labels.push($(this).text());
                });
                return labels.join(' - ');
            },
            buttonWidth: '100%',
            dropRight: true,
            enableFiltering: true,
            enableCaseInsensitiveFiltering: true,
            includeFilterClearBtn: true,
            filterPlaceholder: 'Nhập nội dung tìm kiếm',
            onDropdownHide: function () {
                $('.multiselect-clear-filter').click();
            }
        });

        var _slcField = ',' + slcField.toString() + ',';
        ComboUtil.getComboMultiSelect('cboATTR_CATEGORY_VAL', _opt.sqlComboField, [{
            "name": "[0]",
            "value": tenant_id
        }, {"name": "[1]", "value": _slcField}]);
        $('#cboATTR_CATEGORY_VAL option').prop('selected', true);
    }

    function _loadGridDM1() {
        var _opt = _self._formOpt;
        var sqlGrid;
        var parSqlGridLeft;
        fieldCode = $('#txtFIELD_CODE2').val().trim().toUpperCase();
        fieldName = $('#txtFIELD_NAME').val().trim().toUpperCase();
        fieldType = $('#cboFIELD_TYPE').val();
        fieldCodeIsNull = fieldCode == '' ? -1 : 0;
        fieldNameIsNull = fieldName == '' ? -1 : 0;
        var _slcField = ',' + slcField.toString() + ',';

        sqlGrid = _opt._gridLeftOpt._gridSql1;
        parSqlGridLeft = RSUtil.buildParam("", [tenant_id, fieldType, fieldType, fieldParent, fieldParent, fieldCode, fieldCodeIsNull, fieldName, fieldNameIsNull, _slcField]);

        var _colsGridLeft = BTUtil.buildHeader(_opt._gridLeftOpt._grid);
        var _optGrid = {
            formatLoadingMessage: function () {
                return 'Đang tải dữ liệu, vui lòng chờ...';
            }
        };
        BTUtil.loadGrid(_opt._gridObj, _colsGridLeft, sqlGrid, parSqlGridLeft, _optGrid);
    }

    function _loadGridDM2() {
        var _opt = _self._formOpt;
        var sqlGrid;
        var parSqlGridLeft;
        fieldCode = $('#txtFIELD_CODE22').val().trim().toUpperCase();
        fieldName = $('#txtFIELD_NAME2').val().trim().toUpperCase();
        fieldType = $('#cboFIELD_TYPE2').val();
        fieldCodeIsNull = fieldCode == '' ? -1 : 0;
        fieldNameIsNull = fieldName == '' ? -1 : 0;
        var _slcField = ',' + slcField.toString() + ',';

        parSqlGridLeft = RSUtil.buildParam("", [tenant_id, fieldType, fieldType, fieldParent2, fieldParent2, fieldCode, fieldCodeIsNull, fieldName, fieldNameIsNull, _slcField]);

        var json = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt._gridLeftOpt._gridSql2, parSqlGridLeft));

        $('#grdObj2').bootstrapTable('destroy').bootstrapTable({
            escape: false,
            columns: [{
                checkbox: true,
                align: 'center',
                valign: 'middle'
            }, {
                field: 'FIELD_CODE',
                title: 'Mã danh mục',
                sortable: false,
                align: 'left',
                width: '115px'

            },
                {
                    field: 'FIELD_NAME',
                    title: 'Tên danh mục',
                    sortable: false,
                    align: 'left',
                    width: '400px'
                },
                {
                    field: 'PARENT_CODE',
                    title: 'Mã danh mục cha',
                    sortable: false,
                    align: 'left',
                    width: '140px'
                },
                {
                    field: 'PARENT_NAME',
                    title: 'Tên danh mục cha',
                    sortable: false,
                    align: 'left',
                    width: '160px'
                },
                {
                    field: 'FIELD_TYPE_CODE',
                    title: 'Mã loại danh mục',
                    sortable: false,
                    align: 'left',
                    width: '144px'
                },
                {
                    field: 'FIELD_TYPE_NAME',
                    title: 'Tên loại danh mục',
                    sortable: false,
                    align: 'left',
                    width: '160px'
                }
            ],
            pageSize: 10,
            data: json
        }).on(function () {
        });
    }

    function _loadGridDM() {
        _loadGridDM1();
        _loadGridDM2();
    }

    function _initTable() {
        //kiểm tra xem báo cáo là nhóm hay là báo cáo
        //nếu là báo cáo thì mới hiển thị table
        var _opt = _self._formOpt;
        $('#tblReport thead').html('');
        $('#tblReport tbody').html('');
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
                $('#tblReport thead').html('');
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
                $('#tblReport thead').html(strHeader);
                $('#tblReport tbody').html('');
                var strHtml = '<tr>';
                for (var i = 0; i < srcHeader.length; i++) {
                    var item = srcHeader[i];
                    if (item.IS_DEFAULT != 1 || (item.IS_DEFAULT == 1 && item.IS_HIDDEN == 0)) {
                        strHtml += '<td style="width:' + item.COL_WIDTH + 'px; min-width:' + item.COL_WIDTH + 'px"><div class="ruler"><span>' + item.COL_WIDTH + '</span></div></td>';
                    }
                }
                strHtml += '</tr>';
                $('#tblReport tbody').html(strHtml);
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

    this.doSave = function () {
        console.log('Attr doSave');
        var htmlHeader = $("#tblReportHeader").html();
        console.log(htmlHeader);
        var _self = this;
        var _opt = _self._formOpt;
        var objSave = {};
        var obj_id = FormObjData.obj_id;
        var _id = FormObjData.attr_id;
        var valid = _self.validator.validateForm();
        //alert('valid='+valid);
        if (valid) {
            objSave[_opt._keyFld] = _id.toString();
            FormUtil.setFormToObject(_opt._rightId, '', objSave);

            //Check loại thuộc tính
            if (objSave.ATTR_CATEGORY == CONST.ATTR_CATEGORY.GROUP) {
                if (!objSave.ATTR_CATEGORY_GROUP) {
                    alertify.error('Tên nhóm chưa được nhập!');
                    return;
                }
                objSave.ATTR_CATEGORY_VALUE = objSave.ATTR_CATEGORY_GROUP
            } else if (objSave.ATTR_CATEGORY == CONST.ATTR_CATEGORY.LIST) {
                if (!objSave.ATTR_CATEGORY_VAL) {
                    alertify.error('Bạn chưa chọn danh mục vào danh sách!');
                    return;
                }
                objSave.ATTR_CATEGORY_VALUE = objSave.ATTR_CATEGORY_VAL.toString();
            } else {
                objSave.ATTR_CATEGORY = "";
                objSave.ATTR_CATEGORY_VALUE = "";
            }

            if (objSave.DISPLAY_ORDER.length > 10) {
                DlgUtil.showMsg("Thứ tự hiển thị tối đa 10 ký tự!");
                return;
            }
            //thực hiện validate công thức trước khi thêm mới
            //LẤY DANH SÁCH THUÔC TÍNH CỦA BÁO CÁO
            var sql_par = RSUtil.buildParam("", [tenant_id, obj_id]);
            var jsonAttr = JSON.parse(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetAllAttr, sql_par));
            if (_id == -1) {
                jsonAttr.push({ATTR_CODE: objSave.ATTR_CODE, ATTR_TYPE: objSave.ATTR_TYPE, IS_DEFAULT: 0, ISLEAF: 1});
            }
            //nếu là thêm mới thì add thêm
            var checkFormula = validateFormula(objSave.FORMULA, jsonAttr, objSave.ATTR_CODE);
            if (checkFormula.err > 0) {
                var sqlSaveAttr = _opt.sqlSaveAttr;
                if(config_64 == 1){
                    sqlSaveAttr = _opt.sqlSaveAttr_V2
                }
                var ret = jsonrpc.AjaxJson.ajaxCALL_SP_S(sqlSaveAttr, tenant_id + '$' + obj_id + '$' + JSON.stringify(objSave));
                ret = parseInt(ret);
                if (ret > 0) {
                    if (_id > 0) {
                        alertify.success('Bạn đã cập nhật thuộc tính thành công!');
                    } else {
                        alertify.success('Bạn đã thêm mới thuộc tính thành công!');
                    }
                    if(config_64 == 1){
                        _self.loadTree_V2()
                    }else{
                        _self.loadTree();
                    }
                    _id = ret;
                    FormObjData.attr_id = _id;
                    _self.showInfo(_id);
                    _initTable();
                    saveHeaderTable(obj_id);
                } else {
                    switch (ret) {
                        case -1:
                            alertify.error('Mã thuộc tính đã tồn tại!');
                            break;
                        case -2:
                            alertify.error('Số thuộc tính kiểu số đã đến giới hạn 100 thuộc tính. Bạn không thể thêm được thuộc tính!');
                            break;
                        case -4:
                            alertify.error('Số thuộc tính kiểu chữ đã đến giới hạn 50 thuộc tính. Bạn không thể thêm được thuộc tính!');
                            break;
                        case -3:
                            alertify.error('Báo cáo đã được kích hoạt không thể cập nhật!');
                            break;
                        default:
                            if (_id > 0) {
                                alertify.error('Có lỗi xảy ra khi cập nhật thuộc tính!');
                            } else {
                                alertify.error('Có lỗi xảy ra khi thêm mới thuộc tính!');
                            }
                            break;
                    }
                }
            } else {
                alertify.error(checkFormula.msg);
            }
        }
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

    function validateFormula(_formula, jsonAttr, attr_code_current) {
        try {
            var arrayFormulaAdv = ['MN_INC', 'INCMN_PRE', 'YPRE', 'PQY', '12MPRE', 'PRE', 'INC_M', 'INC_Q', 'INC_CQ', 'INC_D', 'INC_CD'];

            if (addEXTM.includes(',1,')) {
                arrayFormulaAdv.push("EXTM");
            }

            if (addEXTM.includes(',2,')) {
                arrayFormulaAdv.push("EXM");
            }

            if (FormUtil.isEmpty(_formula)) return {err: 1, msg: ''};
            var _formulaTmp = FormUtil.unescape(_formula);
            if (jsonAttr != null && jsonAttr.length > 0) {
                var _fd = _formula.match(/\{(.*?)\}/ig);
                //kiểm tra xem các thành phần có đúng mã thuộc tính không
                for (var i = 0; i < _fd.length; i++) {
                    var item = _fd[i].replace('{', '').replace('}', '');
                    //xác định xem công thức có chứa kỳ trước hay ko
                    var attr_code = '';
                    if (item.split('#').length > 1) {
                        if (item.split('#').length > 2) {
                            return {err: -4, msg: 'Thuộc tính ' + item + ' không xác định được định dạng'};
                        } else {
                            //kiểm tra mã công thức adv
                            var preFix = item.split('#')[0];
                            if (arrayFormulaAdv.includes(preFix.toUpperCase()) == false) {
                                return {
                                    err: -5,
                                    msg: 'Thuộc tính ' + item + ' không xác định được mã công thức mở rộng'
                                };
                            } else {
                                attr_code = item.split('#')[1];
                            }
                        }
                    } else {
                        attr_code = item;
                    }
                    if (attr_code == attr_code_current) {
                        return {
                            err: -8,
                            msg: 'Thuộc tính ' + attr_code + ' không được nằm trong công thức của chính nó.'
                        };
                    }
                    var jsonAttrTmp = jQuery.grep(jsonAttr, function (n, i) {
                        return (n.ATTR_CODE == attr_code);
                    });
                    if (jsonAttrTmp.length == 0) {
                        return {err: -2, msg: 'Thuộc tính ' + attr_code + ' chưa được khai báo'};
                    }
                    //kiểm tra kiểu thuộc tính có phải là default ko
                    if (jsonAttrTmp[0].IS_DEFAULT == 1) {
                        return {err: -7, msg: 'Thuộc tính ' + item + ' không hợp lệ do là thuộc tính mặc định'};
                    }
                    //kiểm tra kiểu thuộc tính có phải là string ko
                    if (jsonAttrTmp[0].ATTR_TYPE == CONST.ATTR_TYPE.STRING) {
                        return {err: -6, msg: 'Thuộc tính ' + item + ' không hợp lệ do có kiểu là string'};
                    }
                    //kiểm tra thuộc tính công thức có con hay không
                    //nếu có con thì không cho phép nhập
                    if (jsonAttrTmp[0].IS_LEAF == 0) {
                        return {
                            err: -3,
                            msg: 'Thuộc tính ' + attr_code + ' là thuộc tính cha nên không được thêm trong ràng buộc'
                        };
                    }
                }
                //kiểm tra công thức
                for (var i = 0; i < _fd.length; i++) {
                    _formulaTmp = _formulaTmp.replace(_fd[i], '1');
                }
                try {
                    var checkRule = Number.isFinite(eval(_formulaTmp));		//nếu công thực thực thị là chia cho 0 thì vẫn cho phép
                    return {err: 1, msg: ''};
                } catch (ex) {
                    return {err: -99, msg: 'Không xác định được công thức'};
                }

            } else {
                return {err: -1, msg: 'Thuộc tính chưa được khai báo'};
            }
        } catch (e) {
            return {err: -99, msg: 'Không xác định được công thức'};
        }
    }

    function _bindTabModal() {

        $('#modalDanhMuc ul.tabs').each(function () {
            // For each set of tabs, we want to keep track of
            // which tab is active and its associated content
            var $active, $contentL, $content, $links = $(this).find('a');

            // If the location.hash matches one of the links, use that as the active tab.
            // If no match is found, use the first link as the initial active tab.
            $active = $($links.filter('[href="' + location.hash + '"]')[0] || $links[0]);
            $active.addClass('active');

            $content = $($active[0].hash);
            $contentL = $('#' + $content.attr("sidebar"));
            // Hide the remaining content
            $links.not($active).each(function () {
                var hid = $(this.hash);
                var hidL = $('#' + hid.attr("sidebar"));
                hid.hide();
                hidL.hide();
            });

            // Bind the click event handler
            $(this).on('click', 'a', function (e) {
                // Make the old tab inactive.
                $active.removeClass('active');
                $content.hide();
                $contentL.hide();
                // Update the variables with the new link and content
                $active = $(this);
                FormData.activeTabId = $active.attr("id");
                $content = $(this.hash);
                $contentL = $('#' + $content.attr("sidebar"));
                // Make the tab active.
                $active.addClass('active');
                $content.show();
                $contentL.show();
                // Prevent the anchor's default click action
                e.preventDefault();
                //_loadGridDM();
            });
        });
    }


    function getTenant() {
        var _opt = _self._formOpt;
        var sql_par = RSUtil.buildParam("", [tenant_id]);
        tenant = RSUtil.parseJson(jsonrpc.AjaxJson.ajaxExecuteQueryO(_opt.sqlGetTenant, sql_par))[0];
    }
}

