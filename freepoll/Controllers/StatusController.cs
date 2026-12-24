﻿using freepoll.Common;
using freepoll.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;

namespace freepoll.Controllers
{
    [Route("api/status")]
    public class StatusController : Controller
    {
        private readonly FreePollDBContext _dBContext;
        private readonly IMemoryCache _memoryCache;

        public StatusController(FreePollDBContext dBContext, IMemoryCache memoryCache)
        {
            _dBContext = dBContext;
            _memoryCache = memoryCache;
        }

        // Writes change shared lookup data, so they need a signed-in session.
        private bool IsSignedIn()
        {
            string userId = Request.Headers[Constants.UserToken];
            if (string.IsNullOrEmpty(userId)) return false;
            _memoryCache.TryGetValue(userId, out User user);
            return user != null;
        }

        [HttpGet]
        public List<Status> GetStatus()
        {
            return _dBContext.Status.ToList();
        }

        [HttpGet]
        [Route("{id}")]
        public Status GetStatusById(int id)
        {
            return _dBContext.Status.FirstOrDefault(x => x.Statusid == id);
        }

        [HttpPut]
        public IActionResult PutStatus(Status status)
        {
            if (!IsSignedIn()) return Unauthorized(ResponseMessages.Messages.UserNotFoundError);
            _dBContext.Status.Add(status);
            _dBContext.SaveChanges();
            return Ok(status);
        }

        [HttpPost]
        public IActionResult UpdateStatus(Status status)
        {
            if (!IsSignedIn()) return Unauthorized(ResponseMessages.Messages.UserNotFoundError);
            _dBContext.Status.Update(status);
            _dBContext.SaveChanges();
            return Ok(status);
        }

        [HttpDelete]
        [Route("{id}")]
        public IActionResult DeleteStatus(int id)
        {
            if (!IsSignedIn()) return Unauthorized(ResponseMessages.Messages.UserNotFoundError);
            try
            {
                Status s = _dBContext.Status.Where(x => x.Statusid == id).FirstOrDefault();
                _dBContext.Remove(s);
                _dBContext.SaveChanges();
                return Ok(true);
            }
            catch (Exception)
            {
                return BadRequest();
            }
        }
    }
}
