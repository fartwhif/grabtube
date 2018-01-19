$("#test").on("click", function () {
    $('#streamPlayer source').attr('src', "stream.mp4");
    $("#streamPlayer")[0].load();
});

$("#streamPlayer")[0].addEventListener('ended', function () {
    $('#streamPlayer source').attr('src', "stream.mp4");
    $("#streamPlayer")[0].load();
}, false);


function startLoop() {

    var r = function () {
        $.getJSON("update", { playing: $("#streamPlayer")[0].played.length > 0 })
          .done(function (data) {
              console.log(JSON.stringify(data));

              if (data.Reset)
              {
                  $('#streamPlayer source').attr('src', "stream.mp4");
                  $("#streamPlayer")[0].load();
              }

              if (data.MoreAvailable)
                  $("#test").prop("disabled", false);
              else
                  $("#test").prop("disabled", true);

              setTimeout(r, 1000);
          })
          .fail(function (jqxhr, textStatus, error) {
              var err = textStatus + ", " + error;
              console.log("Request Failed: " + err);
              setTimeout(r, 1000);
          });
    }

    setTimeout(r, 1000);
}
startLoop();