/*
var AesUtil = function(keySize, iterationCount,salt, iv) {
  this.keySize = keySize / 32;
  this.iterationCount = iterationCount;
  this.salt = salt;
  this.iv = iv;
  
};
*/
var toHex = function(obj) {
		var str=JSON.stringify(obj);
		var hex = '';
	    for(var i=0;i<str.length;i++) {
	        hex += ''+str.charCodeAt(i).toString(16);
	    }
	    return hex;
	}
var AesUtil = function(newOpt) {
	var defOpt={
			keySize:128,
			iterationCount: 100,
			salt:'3FF2EC019C627B945225DEBAD71A01B6985FE84C95A70EB132882F88C0A59A55',
			iv:'F27D5C9927726BCEFE7510B1BDD3D137',
	};
	 var opt=$.extend(defOpt,newOpt);
	  this.keySize = opt.keySize / 32;
	  this.iterationCount = opt.iterationCount;
	  this.salt = opt.salt;
	  this.iv = opt.iv;
	  this.passPhrase=passPhrase;
	  this.key=this.generateKey(this.salt,this.passPhrase);
	};
AesUtil.prototype.generateKey = function(salt, passPhrase) {
  var key = CryptoJS.PBKDF2(
      passPhrase, 
      CryptoJS.enc.Hex.parse(salt),{ keySize: this.keySize, iterations: this.iterationCount });
  return key;
}

AesUtil.prototype.encrypt = function(plainText) {
  //var key = this.generateKey(this.salt, passPhrase);
  var encrypted = CryptoJS.AES.encrypt(
      plainText,
      this.key,
      { iv: CryptoJS.enc.Hex.parse(this.iv) });
  return encrypted.ciphertext.toString(CryptoJS.enc.Base64);
}

AesUtil.prototype.decrypt = function(cipherText) {
  //var key = this.generateKey(this.salt, passPhrase);
	console.log('this.key='+this.key);
  var cipherParams = CryptoJS.lib.CipherParams.create({
    ciphertext: CryptoJS.enc.Base64.parse(cipherText)
  });
  var decrypted = CryptoJS.AES.decrypt(
      cipherParams,
      this.key,
      { iv: CryptoJS.enc.Hex.parse(this.iv) });
  return decrypted.toString(CryptoJS.enc.Utf8);
}
