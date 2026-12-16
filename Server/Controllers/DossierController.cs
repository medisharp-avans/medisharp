using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;


namespace Server.Controllers
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class DossierController() : ControllerBase
    {
        // GET: api/<DossierController>
        [HttpGet]
        public IEnumerable<string> Get()
        {
            return new string[] { "value1", "value2" };
        }

        // GET api/<DossierController>/5
        [HttpGet("{id}")]
        public string Get(int id)
        {
            return "value";
        }

        // POST api/<DossierController>
        [HttpPost]
        public void Post([FromBody] string value)
        {
        }

        // PUT api/<DossierController>/5
        [HttpPut("{id}")]
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/<DossierController>/5
        [HttpDelete("{id}")]
        public void Delete(int id)
        {
        }
    }
}
